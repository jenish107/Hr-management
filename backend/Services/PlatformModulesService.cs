using System.Security.Cryptography;
using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace HrManagement.Backend.Services;

public sealed class PlatformModulesService
{
    private readonly HrDataStore _store;
    private readonly NotificationStreamService _streamService;
    private readonly string _documentRoot;
    private readonly IMongoCollection<NotificationRecord> _notifications;
    private readonly IMongoCollection<AnnouncementRecord> _announcements;
    private readonly IMongoCollection<DocumentMetadata> _documents;
    private readonly IMongoCollection<Employee> _employees;
    private readonly IMongoCollection<Department> _departments;
    private readonly IMongoCollection<AttendanceRecord> _attendance;
    private readonly IMongoCollection<LeaveRequest> _leaves;
    private readonly IMongoCollection<JobOpening> _jobs;
    private readonly IMongoCollection<CandidateRecord> _candidates;
    private readonly IMongoCollection<TrainingProgram> _programs;
    private readonly IMongoCollection<TrainingEnrollment> _enrollments;
    private readonly IMongoCollection<CompanyAsset> _assets;
    private readonly IMongoCollection<ExpenseClaim> _expenses;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".doc", ".docx", ".png", ".jpg", ".jpeg", ".txt", ".csv", ".xlsx"
    };
    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    public PlatformModulesService(
        IOptions<MongoDbSettings> options,
        HrDataStore store,
        NotificationStreamService streamService,
        IWebHostEnvironment env)
    {
        _store = store;
        _streamService = streamService;
        _documentRoot = Path.Combine(env.ContentRootPath, "App_Data", "documents");
        Directory.CreateDirectory(_documentRoot);

        var client = new MongoClient(options.Value.ConnectionString);
        var db = client.GetDatabase(options.Value.DatabaseName);

        _notifications = db.GetCollection<NotificationRecord>("notifications");
        _announcements = db.GetCollection<AnnouncementRecord>("announcements");
        _documents = db.GetCollection<DocumentMetadata>("documents");
        _employees = db.GetCollection<Employee>("employees");
        _departments = db.GetCollection<Department>("departments");
        _attendance = db.GetCollection<AttendanceRecord>("attendance_records");
        _leaves = db.GetCollection<LeaveRequest>("leave_requests");
        _jobs = db.GetCollection<JobOpening>("job_openings");
        _candidates = db.GetCollection<CandidateRecord>("candidates");
        _programs = db.GetCollection<TrainingProgram>("training_programs");
        _enrollments = db.GetCollection<TrainingEnrollment>("training_enrollments");
        _assets = db.GetCollection<CompanyAsset>("assets");
        _expenses = db.GetCollection<ExpenseClaim>("expense_claims");

        EnsureIndexes();
    }

    private void EnsureIndexes()
    {
        try
        {
            _notifications.Indexes.CreateOne(new CreateIndexModel<NotificationRecord>(
                Builders<NotificationRecord>.IndexKeys.Ascending(n => n.RecipientUserId).Descending(n => n.CreatedAtUtc),
                new CreateIndexOptions { Name = "ix_notif_user_created" }));
            _notifications.Indexes.CreateOne(new CreateIndexModel<NotificationRecord>(
                Builders<NotificationRecord>.IndexKeys.Ascending(n => n.RecipientUserId).Ascending(n => n.IsRead),
                new CreateIndexOptions { Name = "ix_notif_user_read" }));
            _documents.Indexes.CreateOne(new CreateIndexModel<DocumentMetadata>(
                Builders<DocumentMetadata>.IndexKeys.Ascending(d => d.EmployeeId).Ascending(d => d.Category),
                new CreateIndexOptions { Name = "ix_docs_emp_cat" }));
        }
        catch { }
    }

    // === Phase 13 / E: Notifications (persist first, then broadcast over SSE) ===
    public NotificationRecord CreateNotification(
        int recipientUserId,
        string title,
        string message,
        string category = "System",
        string? linkUrl = null,
        string module = "System",
        int? referenceId = null,
        string type = "Info")
    {
        if (recipientUserId <= 0)
            throw new ArgumentOutOfRangeException(nameof(recipientUserId));

        var trimmedTitle = title.Trim();
        var trimmedMessage = message.Trim();

        // Lightweight duplicate suppression within 10 seconds
        var cutoff = DateTime.UtcNow.AddSeconds(-10);
        var existing = _notifications.Find(n =>
            n.RecipientUserId == recipientUserId &&
            n.Title == trimmedTitle &&
            n.Message == trimmedMessage &&
            n.Module == module &&
            n.ReferenceId == referenceId &&
            n.CreatedAtUtc >= cutoff).FirstOrDefault();

        if (existing is not null)
            return existing;

        var rec = new NotificationRecord
        {
            Id = _store.AllocateNextId("notifications"),
            RecipientUserId = recipientUserId,
            Title = trimmedTitle,
            Message = trimmedMessage,
            Type = type,
            Category = category,
            Module = module,
            ReferenceId = referenceId,
            LinkUrl = linkUrl,
            IsRead = false,
            CreatedAtUtc = DateTime.UtcNow
        };

        // 1. Persist to MongoDB first so disconnected clients never lose notifications.
        _notifications.InsertOne(rec);
        // 2. Broadcast to live SSE connections for this user.
        _streamService.Publish(rec);
        return rec;
    }

    public void NotifyEmployeeSafe(
        int? employeeId,
        string title,
        string message,
        string module,
        int? referenceId = null,
        string? linkUrl = null,
        string type = "Info")
    {
        try
        {
            if (!employeeId.HasValue || employeeId.Value <= 0) return;
            var emp = _store.GetEmployeeById(employeeId.Value);
            if (emp is null) return;
            var user = _store.FindUserByEmail(emp.Email);
            if (user is null || !user.IsActive) return;

            CreateNotification(user.Id, title, message, module, linkUrl, module, referenceId, type);
        }
        catch { /* Notifications must never break core HR transactions. */ }
    }

    public void NotifyUserSafe(
        int? userId,
        string title,
        string message,
        string module,
        int? referenceId = null,
        string? linkUrl = null,
        string type = "Info")
    {
        try
        {
            if (!userId.HasValue || userId.Value <= 0) return;
            var user = _store.FindUserById(userId.Value);
            if (user is null || !user.IsActive) return;

            CreateNotification(user.Id, title, message, module, linkUrl, module, referenceId, type);
        }
        catch { /* Notifications must never break core HR transactions. */ }
    }

    public List<NotificationRecord> GetUserNotifications(int userId, int page = 1, int pageSize = 50)
    {
        var safePage = Math.Max(1, page);
        var safeSize = Math.Clamp(pageSize, 1, 100);
        return _notifications.Find(n => n.RecipientUserId == userId)
            .SortByDescending(n => n.CreatedAtUtc)
            .Skip((safePage - 1) * safeSize)
            .Limit(safeSize)
            .ToList();
    }

    public bool DeleteNotification(int id, int userId)
    {
        var result = _notifications.DeleteOne(n => n.Id == id && n.RecipientUserId == userId);
        return result.DeletedCount > 0;
    }

    public int GetUnreadCount(int userId) =>
        (int)_notifications.CountDocuments(n => n.RecipientUserId == userId && !n.IsRead);

    public NotificationRecord? MarkRead(int id, int userId) =>
        _notifications.FindOneAndUpdate(
            n => n.Id == id && n.RecipientUserId == userId,
            Builders<NotificationRecord>.Update.Set(n => n.IsRead, true).Set(n => n.ReadAtUtc, DateTime.UtcNow),
            new FindOneAndUpdateOptions<NotificationRecord> { ReturnDocument = ReturnDocument.After });

    public long MarkAllRead(int userId) =>
        _notifications.UpdateMany(
            n => n.RecipientUserId == userId && !n.IsRead,
            Builders<NotificationRecord>.Update.Set(n => n.IsRead, true).Set(n => n.ReadAtUtc, DateTime.UtcNow)).ModifiedCount;

    public List<AnnouncementRecord> GetAnnouncements() =>
        _announcements.Find(FilterDefinition<AnnouncementRecord>.Empty).SortByDescending(a => a.CreatedAtUtc).ToList();

    public AnnouncementRecord CreateAnnouncement(AnnouncementRecord a)
    {
        a.Id = _store.AllocateNextId("announcements");
        a.CreatedAtUtc = DateTime.UtcNow;
        _announcements.InsertOne(a);
        return a;
    }

    // === Phase 14: Documents ===
    public List<DocumentMetadata> GetDocuments(HashSet<int>? scopedEmployeeIds, string? category = null)
    {
        var filter = string.IsNullOrWhiteSpace(category)
            ? FilterDefinition<DocumentMetadata>.Empty
            : Builders<DocumentMetadata>.Filter.Eq(d => d.Category, category.Trim());
        var list = _documents.Find(filter).SortByDescending(d => d.UploadedAtUtc).ToList();
        return scopedEmployeeIds is null
            ? list
            : list.Where(d => d.EmployeeId is null || scopedEmployeeIds.Contains(d.EmployeeId.Value)).ToList();
    }

    public DocumentMetadata? GetDocumentById(int id) => _documents.Find(d => d.Id == id).FirstOrDefault();

    public async Task<(DocumentMetadata? Doc, string? Error)> UploadDocumentAsync(
        IFormFile file,
        string title,
        string category,
        int? employeeId,
        DateOnly? expiryDate,
        int uploadedByUserId)
    {
        if (file.Length == 0) return (null, "File is empty.");
        if (file.Length > MaxFileSizeBytes) return (null, "File exceeds maximum size limit (10 MB).");

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
        {
            return (null, $"File type '{ext}' is not allowed. Permitted: {string.Join(", ", AllowedExtensions)}.");
        }

        var storedName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(_documentRoot, storedName);

        string checksum;
        await using (var fs = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write))
        {
            await file.CopyToAsync(fs);
        }
        await using (var readFs = File.OpenRead(fullPath))
        {
            var hash = await SHA256.HashDataAsync(readFs);
            checksum = Convert.ToHexString(hash);
        }

        var meta = new DocumentMetadata
        {
            Id = _store.AllocateNextId("documents"),
            EmployeeId = employeeId,
            Title = string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(file.FileName) : title.Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? "Policy" : category.Trim(),
            OriginalFileName = Path.GetFileName(file.FileName),
            StoredFileName = storedName,
            ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            SizeBytes = file.Length,
            Sha256Checksum = checksum,
            ExpiryDate = expiryDate,
            IsVerified = false,
            UploadedByUserId = uploadedByUserId,
            UploadedAtUtc = DateTime.UtcNow
        };
        _documents.InsertOne(meta);
        return (meta, null);
    }

    public string GetDocumentFullPath(DocumentMetadata meta)
    {
        var safeFileName = Path.GetFileName(meta.StoredFileName);
        return Path.Combine(_documentRoot, safeFileName);
    }

    public DocumentMetadata? VerifyDocument(int id, bool isVerified) =>
        _documents.FindOneAndUpdate(
            d => d.Id == id,
            Builders<DocumentMetadata>.Update.Set(d => d.IsVerified, isVerified),
            new FindOneAndUpdateOptions<DocumentMetadata> { ReturnDocument = ReturnDocument.After });

    // === Phase 15: HR Analytics ===
    public HrAnalyticsOverview GetAnalyticsOverview(bool includePayroll)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var emps = _employees.Find(FilterDefinition<Employee>.Empty).ToList();
        var depts = _departments.Find(FilterDefinition<Department>.Empty).SortBy(d => d.Name).ToList();
        var todayPresent = (int)_attendance.CountDocuments(a =>
            a.Date == today &&
            (a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Remote || a.Status == AttendanceStatus.Late));
        var leaves = _leaves.Find(FilterDefinition<LeaveRequest>.Empty).ToList();
        var jobs = _jobs.Find(FilterDefinition<JobOpening>.Empty).ToList();
        var candidates = _candidates.Find(FilterDefinition<CandidateRecord>.Empty).ToList();
        var programsCount = (int)_programs.CountDocuments(FilterDefinition<TrainingProgram>.Empty);
        var completedTrainings = (int)_enrollments.CountDocuments(e => e.Status == "Completed");
        var assets = _assets.Find(FilterDefinition<CompanyAsset>.Empty).ToList();
        var expenses = _expenses.Find(FilterDefinition<ExpenseClaim>.Empty).ToList();

        return new HrAnalyticsOverview
        {
            TotalEmployees = emps.Count,
            ActiveEmployees = emps.Count(e => e.Status == EmployeeStatus.Active),
            OnLeaveEmployees = emps.Count(e => e.Status == EmployeeStatus.OnLeave),
            ProbationEmployees = emps.Count(e => e.Status == EmployeeStatus.Probation),
            TotalDepartments = depts.Count,
            TodayPresentCount = todayPresent,
            PendingLeavesCount = leaves.Count(l => l.Status == LeaveStatus.Pending),
            ApprovedLeavesCount = leaves.Count(l => l.Status == LeaveStatus.Approved),
            TotalAnnualPayroll = includePayroll ? emps.Where(e => e.Status != EmployeeStatus.Inactive).Sum(e => e.Salary) : null,
            OpenJobsCount = jobs.Count(j => j.Status == "Open"),
            TotalCandidatesCount = candidates.Count,
            TrainingProgramsCount = programsCount,
            CompletedTrainingsCount = completedTrainings,
            TotalAssetsCount = assets.Count,
            AssignedAssetsCount = assets.Count(a => a.Status == AssetStatus.Assigned),
            PendingExpensesCount = expenses.Count(e => e.Status == ExpenseStatus.Pending),
            ApprovedExpensesTotal = expenses.Where(e => e.Status == ExpenseStatus.Approved || e.Status == ExpenseStatus.Reimbursed).Sum(e => e.Amount),
            DepartmentDistribution = depts.Select(d => new DepartmentHeadcountItem
            {
                DepartmentId = d.Id,
                DepartmentName = d.Name,
                Code = d.Code,
                EmployeeCount = emps.Count(e => e.DepartmentId == d.Id),
                AnnualBudget = includePayroll ? d.AnnualBudget : 0
            }).ToList(),
            RecruitmentPipeline = candidates
                .GroupBy(c => c.Stage.ToString())
                .ToDictionary(g => g.Key, g => g.Count())
        };
    }
}

