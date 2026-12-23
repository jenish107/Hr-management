using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace HrManagement.Backend.Services;

public sealed class HelpdeskService
{
    private readonly HrDataStore _store;
    private readonly PlatformModulesService _platformService;
    private readonly IMongoCollection<HelpdeskTicket> _tickets;
    private readonly IMongoCollection<HelpdeskMessage> _messages;

    private static readonly Dictionary<HelpdeskStatus, HelpdeskStatus[]> AllowedTransitions = new()
    {
        [HelpdeskStatus.Open] = [HelpdeskStatus.Assigned, HelpdeskStatus.InProgress, HelpdeskStatus.WaitingForEmployee, HelpdeskStatus.Resolved, HelpdeskStatus.Closed],
        [HelpdeskStatus.Assigned] = [HelpdeskStatus.InProgress, HelpdeskStatus.WaitingForEmployee, HelpdeskStatus.Resolved, HelpdeskStatus.Closed],
        [HelpdeskStatus.InProgress] = [HelpdeskStatus.Assigned, HelpdeskStatus.WaitingForEmployee, HelpdeskStatus.Resolved, HelpdeskStatus.Closed],
        [HelpdeskStatus.WaitingForEmployee] = [HelpdeskStatus.InProgress, HelpdeskStatus.Resolved, HelpdeskStatus.Closed],
        [HelpdeskStatus.Resolved] = [HelpdeskStatus.Closed, HelpdeskStatus.Reopened],
        [HelpdeskStatus.Closed] = [HelpdeskStatus.Reopened],
        [HelpdeskStatus.Reopened] = [HelpdeskStatus.Assigned, HelpdeskStatus.InProgress, HelpdeskStatus.WaitingForEmployee, HelpdeskStatus.Resolved, HelpdeskStatus.Closed]
    };

    public HelpdeskService(
        IOptions<MongoDbSettings> options,
        HrDataStore store,
        PlatformModulesService platformService)
    {
        _store = store;
        _platformService = platformService;
        var client = new MongoClient(options.Value.ConnectionString);
        var db = client.GetDatabase(options.Value.DatabaseName);

        _tickets = db.GetCollection<HelpdeskTicket>("helpdesk_tickets");
        _messages = db.GetCollection<HelpdeskMessage>("helpdesk_messages");

        EnsureIndexes();
    }

    private void EnsureIndexes()
    {
        try
        {
            _tickets.Indexes.CreateOne(new CreateIndexModel<HelpdeskTicket>(
                Builders<HelpdeskTicket>.IndexKeys.Ascending(t => t.TicketNumber),
                new CreateIndexOptions { Unique = true, Name = "ux_helpdesk_ticket_num" }));
            _tickets.Indexes.CreateOne(new CreateIndexModel<HelpdeskTicket>(
                Builders<HelpdeskTicket>.IndexKeys.Ascending(t => t.Status).Ascending(t => t.Priority),
                new CreateIndexOptions { Name = "ix_helpdesk_status_priority" }));
            _tickets.Indexes.CreateOne(new CreateIndexModel<HelpdeskTicket>(
                Builders<HelpdeskTicket>.IndexKeys.Ascending(t => t.CreatedByUserId),
                new CreateIndexOptions { Name = "ix_helpdesk_creator" }));
            _messages.Indexes.CreateOne(new CreateIndexModel<HelpdeskMessage>(
                Builders<HelpdeskMessage>.IndexKeys.Ascending(m => m.TicketId).Ascending(m => m.CreatedAtUtc),
                new CreateIndexOptions { Name = "ix_helpdesk_messages_ticket" }));
        }
        catch { }
    }

    public int? ResolveOwnEmployeeId(int userId)
    {
        var user = _store.FindUserById(userId);
        if (user is null) return null;
        return user.EmployeeId ?? _store.FindEmployeeByEmail(user.Email)?.Id;
    }

    /// <summary>
    /// Strict confidential HR ticket visibility:
    /// Managers do NOT automatically see their team's HR tickets.
    /// Only ticket owners, assigned HR staff, or users with helpdesk.manage/assign can access a ticket.
    /// </summary>
    public bool CanAccessTicket(HelpdeskTicket ticket, int userId, bool canManageOrAssign)
    {
        if (canManageOrAssign) return true;
        if (ticket.CreatedByUserId == userId) return true;

        var ownEmpId = ResolveOwnEmployeeId(userId);
        if (!ownEmpId.HasValue) return false;

        return ticket.EmployeeId == ownEmpId.Value || ticket.AssignedToEmployeeId == ownEmpId.Value;
    }

    public HelpdeskTicket? GetTicketById(int id) =>
        _tickets.Find(t => t.Id == id).FirstOrDefault();

    public List<HelpdeskTicketViewModel> GetTickets(
        int userId,
        bool canManageOrAssign,
        bool canSeeInternalNotes,
        HelpdeskStatus? status = null,
        HelpdeskCategory? category = null,
        HelpdeskPriority? priority = null,
        string? search = null)
    {
        var filter = FilterDefinition<HelpdeskTicket>.Empty;
        if (status.HasValue)
            filter &= Builders<HelpdeskTicket>.Filter.Eq(t => t.Status, status.Value);
        if (category.HasValue)
            filter &= Builders<HelpdeskTicket>.Filter.Eq(t => t.Category, category.Value);
        if (priority.HasValue)
            filter &= Builders<HelpdeskTicket>.Filter.Eq(t => t.Priority, priority.Value);

        var list = _tickets.Find(filter).SortByDescending(t => t.UpdatedAtUtc).ToList();
        if (!canManageOrAssign)
        {
            list = list.Where(t => CanAccessTicket(t, userId, false)).ToList();
        }

        var ticketIds = list.Select(t => t.Id).ToHashSet();
        var msgFilter = Builders<HelpdeskMessage>.Filter.In(m => m.TicketId, ticketIds);
        if (!canSeeInternalNotes)
        {
            msgFilter &= Builders<HelpdeskMessage>.Filter.Eq(m => m.IsInternalNote, false);
        }
        var msgCounts = _messages.Find(msgFilter).ToList()
            .GroupBy(m => m.TicketId)
            .ToDictionary(g => g.Key, g => g.Count());

        var viewModels = list.Select(t => EnrichTicket(t, msgCounts.GetValueOrDefault(t.Id, 0))).ToList();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLowerInvariant();
            viewModels = viewModels.Where(v =>
                v.TicketNumber.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                v.Subject.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                v.EmployeeName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                v.Description.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return viewModels;
    }

    public HelpdeskDashboardSummary GetSummary(int userId, bool canManageOrAssign, bool canSeeInternalNotes)
    {
        var list = GetTickets(userId, canManageOrAssign, canSeeInternalNotes);
        return new HelpdeskDashboardSummary
        {
            TotalTickets = list.Count,
            OpenCount = list.Count(t => t.Status is HelpdeskStatus.Open or HelpdeskStatus.Reopened),
            InProgressCount = list.Count(t => t.Status is HelpdeskStatus.Assigned or HelpdeskStatus.InProgress),
            WaitingForEmployeeCount = list.Count(t => t.Status == HelpdeskStatus.WaitingForEmployee),
            ResolvedOrClosedCount = list.Count(t => t.Status is HelpdeskStatus.Resolved or HelpdeskStatus.Closed),
            UrgentOrHighCount = list.Count(t =>
                t.Status is not HelpdeskStatus.Resolved and not HelpdeskStatus.Closed &&
                t.Priority is HelpdeskPriority.High or HelpdeskPriority.Urgent)
        };
    }

    public HelpdeskDetailViewModel? GetDetail(int id, bool canSeeInternalNotes)
    {
        var ticket = GetTicketById(id);
        if (ticket is null) return null;

        var msgFilter = Builders<HelpdeskMessage>.Filter.Eq(m => m.TicketId, id);
        if (!canSeeInternalNotes)
        {
            // Strictly exclude private HR internal notes for unauthorized callers
            msgFilter &= Builders<HelpdeskMessage>.Filter.Eq(m => m.IsInternalNote, false);
        }

        var messages = _messages.Find(msgFilter)
            .SortBy(m => m.CreatedAtUtc)
            .ToList();

        var docs = ticket.AttachmentDocumentIds
            .Select(docId => _platformService.GetDocumentById(docId))
            .Where(d => d is not null)
            .Cast<DocumentMetadata>()
            .ToList();

        return new HelpdeskDetailViewModel
        {
            Ticket = EnrichTicket(ticket, messages.Count),
            Messages = messages,
            Attachments = docs
        };
    }

    public HelpdeskTicket CreateTicket(CreateHelpdeskTicketRequest req, int actorUserId)
    {
        var id = _store.AllocateNextId("helpdesk_tickets");
        var empId = ResolveOwnEmployeeId(actorUserId);
        var ticket = new HelpdeskTicket
        {
            Id = id,
            TicketNumber = $"HD-{DateTime.UtcNow.Year}-{id:D4}",
            EmployeeId = empId,
            CreatedByUserId = actorUserId,
            Subject = req.Subject.Trim(),
            Description = req.Description.Trim(),
            Category = req.Category,
            Priority = req.Priority,
            Status = HelpdeskStatus.Open,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };
        _tickets.InsertOne(ticket);
        return ticket;
    }

    public (HelpdeskTicket? Ticket, string? Error, int StatusCode) UpdateTicket(int id, UpdateHelpdeskTicketRequest req)
    {
        var existing = GetTicketById(id);
        if (existing is null) return (null, "Ticket not found.", 404);
        if (existing.Status == HelpdeskStatus.Closed)
            return (null, "Closed tickets cannot be edited. Reopen the ticket first.", 409);

        var updated = _tickets.FindOneAndUpdate(
            t => t.Id == id,
            Builders<HelpdeskTicket>.Update
                .Set(t => t.Subject, req.Subject.Trim())
                .Set(t => t.Description, req.Description.Trim())
                .Set(t => t.Category, req.Category)
                .Set(t => t.Priority, req.Priority)
                .Set(t => t.UpdatedAtUtc, DateTime.UtcNow),
            new FindOneAndUpdateOptions<HelpdeskTicket> { ReturnDocument = ReturnDocument.After });

        return (updated, null, 200);
    }

    public (HelpdeskTicket? Ticket, string? Error, int StatusCode) AssignTicket(int id, int assignedToEmployeeId)
    {
        var existing = GetTicketById(id);
        if (existing is null) return (null, "Ticket not found.", 404);
        if (existing.Status == HelpdeskStatus.Closed)
            return (null, "Closed tickets cannot be assigned.", 409);

        var emp = _store.GetEmployeeById(assignedToEmployeeId);
        if (emp is null) return (null, "Assigned HR employee does not exist.", 400);

        var nextStatus = existing.Status is HelpdeskStatus.Open or HelpdeskStatus.Reopened
            ? HelpdeskStatus.Assigned
            : existing.Status;

        var updated = _tickets.FindOneAndUpdate(
            t => t.Id == id,
            Builders<HelpdeskTicket>.Update
                .Set(t => t.AssignedToEmployeeId, assignedToEmployeeId)
                .Set(t => t.AssignedToName, emp.FullName)
                .Set(t => t.Status, nextStatus)
                .Set(t => t.UpdatedAtUtc, DateTime.UtcNow),
            new FindOneAndUpdateOptions<HelpdeskTicket> { ReturnDocument = ReturnDocument.After });

        return (updated, null, 200);
    }

    public (HelpdeskMessage? Message, string? Error, int StatusCode) AddMessage(
        int ticketId,
        AddHelpdeskMessageRequest req,
        int actorUserId,
        string actorName,
        string actorRole,
        bool isInternalNote)
    {
        var ticket = GetTicketById(ticketId);
        if (ticket is null) return (null, "Ticket not found.", 404);
        if (ticket.Status == HelpdeskStatus.Closed && !isInternalNote)
            return (null, "Cannot post replies to a closed ticket. Reopen it first.", 409);

        var trimmed = req.Message.Trim();
        var cutoff = DateTime.UtcNow.AddSeconds(-5);
        var duplicate = _messages.Find(m =>
            m.TicketId == ticketId &&
            m.SenderUserId == actorUserId &&
            m.IsInternalNote == isInternalNote &&
            m.Message == trimmed &&
            m.CreatedAtUtc >= cutoff).FirstOrDefault();

        if (duplicate is not null)
            return (null, "Duplicate message detected. Please wait a moment before sending again.", 409);

        var msg = new HelpdeskMessage
        {
            Id = _store.AllocateNextId("helpdesk_messages"),
            TicketId = ticketId,
            SenderUserId = actorUserId,
            SenderName = actorName,
            SenderRole = actorRole,
            Message = trimmed,
            AttachmentDocumentIds = req.AttachmentDocumentIds ?? [],
            IsInternalNote = isInternalNote,
            CreatedAtUtc = DateTime.UtcNow
        };
        _messages.InsertOne(msg);

        _tickets.UpdateOne(
            t => t.Id == ticketId,
            Builders<HelpdeskTicket>.Update.Set(t => t.UpdatedAtUtc, DateTime.UtcNow));

        return (msg, null, 201);
    }

    public (HelpdeskTicket? Ticket, string? Error, int StatusCode) UpdateStatus(
        int id,
        HelpdeskStatus nextStatus,
        string? resolutionSummary)
    {
        var existing = GetTicketById(id);
        if (existing is null) return (null, "Ticket not found.", 404);
        if (existing.Status == nextStatus) return (existing, null, 200);

        if (!AllowedTransitions.TryGetValue(existing.Status, out var allowed) || !allowed.Contains(nextStatus))
            return (null, $"Invalid status transition from '{existing.Status}' to '{nextStatus}'.", 409);

        var update = Builders<HelpdeskTicket>.Update
            .Set(t => t.Status, nextStatus)
            .Set(t => t.UpdatedAtUtc, DateTime.UtcNow);

        if (!string.IsNullOrWhiteSpace(resolutionSummary))
            update = update.Set(t => t.ResolutionSummary, resolutionSummary.Trim());

        if (nextStatus == HelpdeskStatus.Resolved)
            update = update.Set(t => t.ResolvedAtUtc, DateTime.UtcNow);
        if (nextStatus == HelpdeskStatus.Closed)
            update = update.Set(t => t.ClosedAtUtc, DateTime.UtcNow);
        if (nextStatus == HelpdeskStatus.Reopened)
            update = update.Set(t => t.ClosedAtUtc, null);

        var updated = _tickets.FindOneAndUpdate(
            t => t.Id == id,
            update,
            new FindOneAndUpdateOptions<HelpdeskTicket> { ReturnDocument = ReturnDocument.After });

        return (updated, null, 200);
    }

    public (HelpdeskTicket? Ticket, string? Error, int StatusCode) LinkAttachment(
        int ticketId,
        int documentId,
        int actorUserId,
        bool canManageDocsOrHelpdesk)
    {
        var ticket = GetTicketById(ticketId);
        if (ticket is null) return (null, "Ticket not found.", 404);

        var doc = _platformService.GetDocumentById(documentId);
        if (doc is null) return (null, "Document not found.", 404);

        if (!canManageDocsOrHelpdesk)
        {
            var ownEmpId = ResolveOwnEmployeeId(actorUserId);
            var ownsDoc = doc.UploadedByUserId == actorUserId ||
                          (ownEmpId.HasValue && doc.EmployeeId == ownEmpId.Value);
            if (!ownsDoc)
                return (null, "You are not authorized to attach this document.", 403);
        }

        var updated = _tickets.FindOneAndUpdate(
            t => t.Id == ticketId,
            Builders<HelpdeskTicket>.Update
                .AddToSet(t => t.AttachmentDocumentIds, documentId)
                .Set(t => t.UpdatedAtUtc, DateTime.UtcNow),
            new FindOneAndUpdateOptions<HelpdeskTicket> { ReturnDocument = ReturnDocument.After });

        return (updated, null, 200);
    }

    private HelpdeskTicketViewModel EnrichTicket(HelpdeskTicket t, int messageCount)
    {
        var emp = t.EmployeeId.HasValue ? _store.GetEmployeeById(t.EmployeeId.Value) : null;
        var creator = emp is null ? _store.FindUserById(t.CreatedByUserId) : null;

        return new HelpdeskTicketViewModel
        {
            Id = t.Id,
            TicketNumber = t.TicketNumber,
            EmployeeId = t.EmployeeId,
            CreatedByUserId = t.CreatedByUserId,
            EmployeeName = emp?.FullName ?? creator?.FullName ?? "Employee",
            EmployeeEmail = emp?.Email ?? creator?.Email ?? "—",
            DepartmentName = emp?.DepartmentName ?? "—",
            Subject = t.Subject,
            Description = t.Description,
            Category = t.Category,
            Priority = t.Priority,
            Status = t.Status,
            AssignedToEmployeeId = t.AssignedToEmployeeId,
            AssignedToName = t.AssignedToName,
            AttachmentDocumentIds = t.AttachmentDocumentIds,
            ResolutionSummary = t.ResolutionSummary,
            CreatedAtUtc = t.CreatedAtUtc,
            UpdatedAtUtc = t.UpdatedAtUtc,
            ResolvedAtUtc = t.ResolvedAtUtc,
            ClosedAtUtc = t.ClosedAtUtc,
            MessageCount = messageCount
        };
    }
}

