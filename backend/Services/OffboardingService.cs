using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace HrManagement.Backend.Services;

public sealed class OffboardingService
{
    private readonly HrDataStore _store;
    private readonly ApprovalWorkflowService _workflowService;
    private readonly IMongoCollection<OffboardingRecord> _records;
    private readonly IMongoCollection<OffboardingTask> _tasks;

    public OffboardingService(
        IOptions<MongoDbSettings> options,
        HrDataStore store,
        ApprovalWorkflowService workflowService)
    {
        _store = store;
        _workflowService = workflowService;
        var client = new MongoClient(options.Value.ConnectionString);
        var db = client.GetDatabase(options.Value.DatabaseName);

        _records = db.GetCollection<OffboardingRecord>("offboarding_records");
        _tasks = db.GetCollection<OffboardingTask>("offboarding_tasks");

        EnsureIndexes();
    }

    private void EnsureIndexes()
    {
        try
        {
            _records.Indexes.CreateOne(new CreateIndexModel<OffboardingRecord>(
                Builders<OffboardingRecord>.IndexKeys.Ascending(r => r.EmployeeId).Ascending(r => r.Status),
                new CreateIndexOptions { Name = "ix_offboarding_emp_status" }));
            _records.Indexes.CreateOne(new CreateIndexModel<OffboardingRecord>(
                Builders<OffboardingRecord>.IndexKeys.Ascending(r => r.LastWorkingDay),
                new CreateIndexOptions { Name = "ix_offboarding_lwd" }));
            _tasks.Indexes.CreateOne(new CreateIndexModel<OffboardingTask>(
                Builders<OffboardingTask>.IndexKeys.Ascending(t => t.OffboardingId).Ascending(t => t.Status),
                new CreateIndexOptions { Name = "ix_offboarding_tasks_parent" }));
        }
        catch { }
    }

    public int? ResolveOwnEmployeeId(int userId)
    {
        var user = _store.FindUserById(userId);
        if (user is null) return null;
        return user.EmployeeId ?? _store.FindEmployeeByEmail(user.Email)?.Id;
    }

    public bool CanAccessRecord(OffboardingRecord record, int userId, string roleCode, bool canManage, bool canClearance)
    {
        if (canManage) return true;

        var scoped = _store.GetScopedEmployeeIds(userId, roleCode);
        if (scoped is null) return true;

        if (scoped.Contains(record.EmployeeId)) return true;

        if (canClearance)
        {
            var hasTask = _tasks
                .Find(t => t.OffboardingId == record.Id)
                .ToList()
                .Any(t => !t.AssignedToEmployeeId.HasValue || scoped.Contains(t.AssignedToEmployeeId.Value));
            if (hasTask) return true;
        }
        else
        {
            var hasAssignedTask = _tasks
                .Find(t => t.OffboardingId == record.Id && t.AssignedToEmployeeId != null)
                .ToList()
                .Any(t => scoped.Contains(t.AssignedToEmployeeId!.Value));
            if (hasAssignedTask) return true;
        }

        return false;
    }

    public List<OffboardingRecordViewModel> GetRecords(
        int userId,
        string roleCode,
        bool canManage,
        bool canClearance,
        OffboardingStatus? status = null,
        string? search = null)
    {
        var filter = status.HasValue
            ? Builders<OffboardingRecord>.Filter.Eq(r => r.Status, status.Value)
            : FilterDefinition<OffboardingRecord>.Empty;

        var items = _records.Find(filter).SortByDescending(r => r.CreatedAtUtc).ToList();
        if (!canManage)
        {
            items = items.Where(r => CanAccessRecord(r, userId, roleCode, false, canClearance)).ToList();
        }

        var recordIds = items.Select(r => r.Id).ToHashSet();
        var allTasks = _tasks.Find(Builders<OffboardingTask>.Filter.In(t => t.OffboardingId, recordIds)).ToList();

        var viewModels = items.Select(r => EnrichViewModel(r, allTasks)).ToList();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLowerInvariant();
            viewModels = viewModels.Where(v =>
                v.EmployeeName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                v.EmployeeCode.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                v.EmployeeEmail.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                v.DepartmentName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return viewModels;
    }

    public OffboardingDashboardSummary GetSummary(int userId, string roleCode, bool canManage, bool canClearance)
    {
        var list = GetRecords(userId, roleCode, canManage, canClearance);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var next30 = today.AddDays(30);

        return new OffboardingDashboardSummary
        {
            TotalRecords = list.Count,
            DraftCount = list.Count(r => r.Status == OffboardingStatus.Draft),
            PendingApprovalCount = list.Count(r => r.Status == OffboardingStatus.PendingApproval),
            ClearancePendingCount = list.Count(r => r.Status is OffboardingStatus.InProgress or OffboardingStatus.ClearancePending),
            CompletedCount = list.Count(r => r.Status == OffboardingStatus.Completed),
            ExitsNext30Days = list.Count(r =>
                r.Status is not OffboardingStatus.Completed and not OffboardingStatus.Cancelled and not OffboardingStatus.Rejected &&
                r.LastWorkingDay >= today && r.LastWorkingDay <= next30),
            AverageClearancePercent = list.Count == 0
                ? 0
                : (int)Math.Round(list.Average(r => r.ClearancePercent))
        };
    }

    public OffboardingRecord? GetRecordById(int id) =>
        _records.Find(r => r.Id == id).FirstOrDefault();

    public OffboardingTask? GetTaskById(int offboardingId, int taskId) =>
        _tasks.Find(t => t.Id == taskId && t.OffboardingId == offboardingId).FirstOrDefault();

    public OffboardingDetailViewModel? GetDetail(int id)
    {
        var record = GetRecordById(id);
        if (record is null) return null;

        var tasks = _tasks.Find(t => t.OffboardingId == id)
            .SortBy(t => t.Category)
            .ThenBy(t => t.Id)
            .ToList();

        ApprovalInstance? instance = null;
        List<ApprovalActionRecord> actions = [];
        if (record.ApprovalInstanceId.HasValue)
        {
            instance = _workflowService.GetInstanceById(record.ApprovalInstanceId.Value);
            if (instance is not null)
            {
                actions = _workflowService.GetInstanceActions(instance.Id);
            }
        }

        return new OffboardingDetailViewModel
        {
            Record = EnrichViewModel(record, tasks),
            Tasks = tasks,
            ApprovalInstance = instance,
            ApprovalActions = actions
        };
    }

    public (OffboardingRecord? Record, string? Error, int StatusCode) Create(
        CreateOffboardingRequest req,
        int actorUserId,
        bool canManage)
    {
        var targetEmployeeId = req.EmployeeId ?? ResolveOwnEmployeeId(actorUserId) ?? 0;
        if (targetEmployeeId <= 0)
            return (null, "A valid employee profile is required to create an offboarding record.", 400);

        if (!canManage)
        {
            var ownId = ResolveOwnEmployeeId(actorUserId);
            if (ownId != targetEmployeeId)
                return (null, "Employees may only submit resignation requests for themselves.", 403);
            if (req.Type != OffboardingType.Resignation)
                return (null, "Employees may only submit Resignation requests.", 403);
        }

        var emp = _store.GetEmployeeById(targetEmployeeId);
        if (emp is null)
            return (null, "Employee not found.", 404);

        if (req.LastWorkingDay < req.ResignationDate)
            return (null, "Last working day cannot be earlier than the resignation date.", 400);

        var activeExisting = _records.Find(r =>
            r.EmployeeId == targetEmployeeId &&
            r.Status != OffboardingStatus.Rejected &&
            r.Status != OffboardingStatus.Cancelled &&
            r.Status != OffboardingStatus.Completed).FirstOrDefault();

        if (activeExisting is not null)
            return (null, "An active offboarding record already exists for this employee.", 409);

        var record = new OffboardingRecord
        {
            Id = _store.AllocateNextId("offboarding_records"),
            EmployeeId = targetEmployeeId,
            Type = req.Type,
            ResignationDate = req.ResignationDate,
            LastWorkingDay = req.LastWorkingDay,
            NoticePeriodDays = Math.Max(0, req.NoticePeriodDays),
            Reason = req.Reason.Trim(),
            Notes = req.Notes.Trim(),
            Status = OffboardingStatus.Draft,
            ClearancePercent = 0,
            SettlementStatus = SettlementStatus.Pending,
            CreatedByUserId = actorUserId,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        _records.InsertOne(record);

        if (req.SeedDefaultClearance)
        {
            SeedDefaultClearanceTasks(record, emp);
            RecalculateClearance(record.Id);
            record = GetRecordById(record.Id) ?? record;
        }

        return (record, null, 201);
    }

    public (OffboardingRecord? Record, string? Error, int StatusCode) Update(int id, UpdateOffboardingRequest req)
    {
        var existing = GetRecordById(id);
        if (existing is null) return (null, "Offboarding record not found.", 404);
        if (existing.Status is OffboardingStatus.Completed or OffboardingStatus.Cancelled)
            return (null, $"Cannot edit an offboarding record in '{existing.Status}' status.", 409);

        if (req.LastWorkingDay < existing.ResignationDate)
            return (null, "Last working day cannot be earlier than the resignation date.", 400);

        var update = Builders<OffboardingRecord>.Update
            .Set(r => r.LastWorkingDay, req.LastWorkingDay)
            .Set(r => r.NoticePeriodDays, Math.Max(0, req.NoticePeriodDays))
            .Set(r => r.Reason, req.Reason.Trim())
            .Set(r => r.Notes, req.Notes.Trim())
            .Set(r => r.UpdatedAtUtc, DateTime.UtcNow);

        if (req.SettlementStatus.HasValue)
            update = update.Set(r => r.SettlementStatus, req.SettlementStatus.Value);
        if (req.FinalSettlementAmount.HasValue)
            update = update.Set(r => r.FinalSettlementAmount, req.FinalSettlementAmount.Value);

        var updated = _records.FindOneAndUpdate(
            r => r.Id == id,
            update,
            new FindOneAndUpdateOptions<OffboardingRecord> { ReturnDocument = ReturnDocument.After });

        return (updated, null, 200);
    }

    public (OffboardingRecord? Record, string? Error, int StatusCode) SubmitForApproval(
        int id,
        int actorUserId,
        bool canManage)
    {
        var existing = GetRecordById(id);
        if (existing is null) return (null, "Offboarding record not found.", 404);

        if (!canManage)
        {
            var ownId = ResolveOwnEmployeeId(actorUserId);
            if (ownId != existing.EmployeeId)
                return (null, "You are not authorized to submit this offboarding record.", 403);
        }

        if (existing.Status is not OffboardingStatus.Draft and not OffboardingStatus.Rejected)
            return (null, $"Only Draft or Rejected records can be submitted for approval (current: {existing.Status}).", 409);

        var emp = _store.GetEmployeeById(existing.EmployeeId);
        var instance = _workflowService.StartInstance(
            module: "Offboarding",
            entityType: "OffboardingRecord",
            entityId: existing.Id,
            requesterEmployeeId: existing.EmployeeId,
            requesterUserId: actorUserId,
            departmentId: emp?.DepartmentId);

        var updated = _records.FindOneAndUpdate(
            r => r.Id == id && (r.Status == OffboardingStatus.Draft || r.Status == OffboardingStatus.Rejected),
            Builders<OffboardingRecord>.Update
                .Set(r => r.Status, OffboardingStatus.PendingApproval)
                .Set(r => r.ApprovalInstanceId, instance?.Id)
                .Set(r => r.RejectionReason, null)
                .Set(r => r.UpdatedAtUtc, DateTime.UtcNow),
            new FindOneAndUpdateOptions<OffboardingRecord> { ReturnDocument = ReturnDocument.After });

        if (updated is null) return (null, "Offboarding status changed concurrently.", 409);
        return (updated, null, 200);
    }

    public (OffboardingRecord? Record, string? Error, int StatusCode) Review(
        int id,
        ReviewOffboardingRequest req,
        int actorUserId,
        string actorEmail,
        string actorRole)
    {
        var existing = GetRecordById(id);
        if (existing is null) return (null, "Offboarding record not found.", 404);

        // Hard rule: employees can never approve or reject their own resignation.
        var actorEmpId = ResolveOwnEmployeeId(actorUserId);
        if (actorEmpId.HasValue && actorEmpId.Value == existing.EmployeeId)
            return (null, "You cannot approve or reject your own offboarding request.", 403);

        if (existing.Status != OffboardingStatus.PendingApproval)
            return (null, $"Only PendingApproval records can be reviewed (current: {existing.Status}).", 409);

        if (req.Action is not ApprovalActionType.Approved and not ApprovalActionType.Rejected)
            return (null, "Only Approved or Rejected actions are valid.", 400);

        if (existing.ApprovalInstanceId.HasValue)
        {
            var (instance, wfError, wfCode) = _workflowService.PerformAction(
                existing.ApprovalInstanceId.Value,
                req.Action,
                actorUserId,
                actorEmail,
                actorRole,
                req.Comment);

            if (wfError is not null)
                return (null, wfError, wfCode);

            if (instance is not null && instance.Status == ApprovalInstanceStatus.Pending)
            {
                return (existing, null, 200);
            }
        }

        // Approving moves the record to ClearancePending (does NOT deactivate account automatically).
        var nextStatus = req.Action == ApprovalActionType.Approved
            ? OffboardingStatus.ClearancePending
            : OffboardingStatus.Rejected;

        var update = Builders<OffboardingRecord>.Update
            .Set(r => r.Status, nextStatus)
            .Set(r => r.UpdatedAtUtc, DateTime.UtcNow);

        if (nextStatus == OffboardingStatus.ClearancePending)
        {
            update = update.Set(r => r.ApprovedAtUtc, DateTime.UtcNow).Set(r => r.RejectionReason, null);
        }
        else
        {
            update = update.Set(r => r.RejectionReason, req.Comment?.Trim());
        }

        var updated = _records.FindOneAndUpdate(
            r => r.Id == id && r.Status == OffboardingStatus.PendingApproval,
            update,
            new FindOneAndUpdateOptions<OffboardingRecord> { ReturnDocument = ReturnDocument.After });

        if (updated is null) return (null, "Offboarding status changed concurrently.", 409);
        return (updated, null, 200);
    }

    public (OffboardingTask? Task, string? Error, int StatusCode) AddTask(int offboardingId, CreateOffboardingTaskRequest req)
    {
        var record = GetRecordById(offboardingId);
        if (record is null) return (null, "Offboarding record not found.", 404);
        if (record.Status is OffboardingStatus.Completed or OffboardingStatus.Cancelled)
            return (null, $"Cannot add tasks to a {record.Status} offboarding record.", 409);

        string? assignedName = null;
        if (req.AssignedToEmployeeId.HasValue)
        {
            var emp = _store.GetEmployeeById(req.AssignedToEmployeeId.Value);
            if (emp is null) return (null, "Assigned employee does not exist.", 400);
            assignedName = emp.FullName;
        }

        var task = new OffboardingTask
        {
            Id = _store.AllocateNextId("offboarding_tasks"),
            OffboardingId = offboardingId,
            Title = req.Title.Trim(),
            Description = req.Description.Trim(),
            Category = req.Category,
            AssignedToEmployeeId = req.AssignedToEmployeeId,
            AssignedToName = assignedName,
            DueDate = req.DueDate ?? record.LastWorkingDay,
            Status = OffboardingTaskStatus.Pending,
            IsRequired = req.IsRequired,
            CreatedAtUtc = DateTime.UtcNow
        };

        _tasks.InsertOne(task);
        RecalculateClearance(offboardingId);
        return (task, null, 201);
    }

    public (OffboardingTask? Task, int ClearancePercent, string? Error, int StatusCode) UpdateTaskStatus(
        int offboardingId,
        int taskId,
        UpdateOffboardingTaskStatusRequest req,
        int actorUserId)
    {
        var record = GetRecordById(offboardingId);
        if (record is null) return (null, 0, "Offboarding record not found.", 404);
        if (record.Status is OffboardingStatus.Completed or OffboardingStatus.Cancelled)
            return (null, record.ClearancePercent, $"Cannot modify tasks for a {record.Status} offboarding record.", 409);

        var update = Builders<OffboardingTask>.Update
            .Set(t => t.Status, req.Status)
            .Set(t => t.CompletionNotes, req.CompletionNotes?.Trim())
            .Set(t => t.CompletedAtUtc, req.Status == OffboardingTaskStatus.Completed ? DateTime.UtcNow : null)
            .Set(t => t.CompletedByUserId, req.Status == OffboardingTaskStatus.Completed ? actorUserId : null);

        var updated = _tasks.FindOneAndUpdate(
            t => t.Id == taskId && t.OffboardingId == offboardingId,
            update,
            new FindOneAndUpdateOptions<OffboardingTask> { ReturnDocument = ReturnDocument.After });

        if (updated is null) return (null, record.ClearancePercent, "Offboarding task not found.", 404);

        var percent = RecalculateClearance(offboardingId);
        return (updated, percent, null, 200);
    }

    public (OffboardingRecord? Record, string? Error, int StatusCode) SaveExitInterview(
        int id,
        SaveExitInterviewRequest req,
        int actorUserId)
    {
        var existing = GetRecordById(id);
        if (existing is null) return (null, "Offboarding record not found.", 404);

        var interview = new ExitInterviewData
        {
            OverallExperienceRating = req.OverallExperienceRating,
            ReasonForLeaving = req.ReasonForLeaving.Trim(),
            LikesAboutCompany = req.LikesAboutCompany.Trim(),
            AreasForImprovement = req.AreasForImprovement.Trim(),
            WouldRecommendCompany = req.WouldRecommendCompany,
            EligibleForRehire = req.EligibleForRehire,
            RecordedAtUtc = DateTime.UtcNow,
            RecordedByUserId = actorUserId
        };

        var updated = _records.FindOneAndUpdate(
            r => r.Id == id,
            Builders<OffboardingRecord>.Update
                .Set(r => r.ExitInterview, interview)
                .Set(r => r.UpdatedAtUtc, DateTime.UtcNow),
            new FindOneAndUpdateOptions<OffboardingRecord> { ReturnDocument = ReturnDocument.After });

        return (updated, null, 200);
    }

    public (OffboardingRecord? Record, bool DeactivatedNow, string? Error, int StatusCode) CompleteOffboarding(
        int id,
        CompleteOffboardingRequest req,
        int actorUserId,
        string actorEmail)
    {
        var existing = GetRecordById(id);
        if (existing is null) return (null, false, "Offboarding record not found.", 404);

        // Idempotency: if already completed, return current state cleanly without re-running deactivation.
        if (existing.Status == OffboardingStatus.Completed)
            return (existing, false, null, 200);

        if (existing.Status is not OffboardingStatus.InProgress and not OffboardingStatus.ClearancePending)
            return (null, false, $"Offboarding must be approved and in clearance before completion (current: {existing.Status}).", 409);

        var incompleteRequired = _tasks.CountDocuments(t =>
            t.OffboardingId == id &&
            t.IsRequired &&
            t.Status != OffboardingTaskStatus.Completed);

        if (incompleteRequired > 0)
            return (null, false, $"Cannot complete offboarding: {incompleteRequired} required clearance task(s) are still incomplete.", 400);

        var update = Builders<OffboardingRecord>.Update
            .Set(r => r.Status, OffboardingStatus.Completed)
            .Set(r => r.ClearancePercent, 100)
            .Set(r => r.CompletedAtUtc, DateTime.UtcNow)
            .Set(r => r.UpdatedAtUtc, DateTime.UtcNow);

        if (req.FinalSettlementStatus.HasValue)
            update = update.Set(r => r.SettlementStatus, req.FinalSettlementStatus.Value);
        if (req.FinalSettlementAmount.HasValue)
            update = update.Set(r => r.FinalSettlementAmount, req.FinalSettlementAmount.Value);

        var claimed = _records.FindOneAndUpdate(
            r => r.Id == id && (r.Status == OffboardingStatus.InProgress || r.Status == OffboardingStatus.ClearancePending),
            update,
            new FindOneAndUpdateOptions<OffboardingRecord> { ReturnDocument = ReturnDocument.After });

        if (claimed is null)
        {
            var latest = GetRecordById(id);
            if (latest?.Status == OffboardingStatus.Completed)
                return (latest, false, null, 200);
            return (null, false, "Offboarding record was modified concurrently.", 409);
        }

        // Preserve historical employee & payroll records; transition lifecycle status only.
        var emp = _store.GetEmployeeById(claimed.EmployeeId);
        if (emp is not null)
        {
            var lifecycleAction = claimed.Type == OffboardingType.Termination
                ? LifecycleAction.Terminate
                : LifecycleAction.Resign;

            _store.TransitionEmployeeLifecycle(
                emp.Id,
                new EmployeeLifecycleRequest
                {
                    Action = lifecycleAction,
                    EffectiveDate = claimed.LastWorkingDay,
                    Reason = claimed.Reason
                },
                actorUserId,
                actorEmail);
        }

        var deactivatedNow = false;
        if (req.DeactivateAccount && !claimed.AccountDeactivated && emp is not null)
        {
            var linkedUser = _store.FindUserByEmail(emp.Email);
            if (linkedUser is not null && linkedUser.IsActive)
            {
                _store.UpdateUserStatus(linkedUser.Id, false); // Also revokes all refresh tokens
                deactivatedNow = true;
            }

            claimed = _records.FindOneAndUpdate(
                r => r.Id == id,
                Builders<OffboardingRecord>.Update
                    .Set(r => r.AccountDeactivated, linkedUser is not null && !linkedUser.IsActive || deactivatedNow)
                    .Set(r => r.AccountDeactivatedAtUtc, DateTime.UtcNow)
                    .Set(r => r.UpdatedAtUtc, DateTime.UtcNow),
                new FindOneAndUpdateOptions<OffboardingRecord> { ReturnDocument = ReturnDocument.After }) ?? claimed;
        }

        return (claimed, deactivatedNow, null, 200);
    }

    private int RecalculateClearance(int offboardingId)
    {
        var tasks = _tasks.Find(t => t.OffboardingId == offboardingId).ToList();
        var percent = tasks.Count == 0
            ? 0
            : (int)Math.Round(tasks.Count(t => t.Status == OffboardingTaskStatus.Completed) * 100.0 / tasks.Count);

        _records.UpdateOne(
            r => r.Id == offboardingId,
            Builders<OffboardingRecord>.Update
                .Set(r => r.ClearancePercent, percent)
                .Set(r => r.UpdatedAtUtc, DateTime.UtcNow));

        return percent;
    }

    private void SeedDefaultClearanceTasks(OffboardingRecord record, EmployeeViewModel emp)
    {
        var defaults = new List<OffboardingTask>
        {
            new()
            {
                Id = _store.AllocateNextId("offboarding_tasks"),
                OffboardingId = record.Id,
                Title = "IT clearance: return laptop, badge & revoke access",
                Description = "Collect company hardware and disable email/SSO accounts on last working day.",
                Category = OffboardingClearanceCategory.IT,
                DueDate = record.LastWorkingDay,
                IsRequired = true
            },
            new()
            {
                Id = _store.AllocateNextId("offboarding_tasks"),
                OffboardingId = record.Id,
                Title = "Finance clearance: settle expenses, advances & final pay",
                Description = "Verify no pending reimbursements, loans, or corporate card balances.",
                Category = OffboardingClearanceCategory.Finance,
                DueDate = record.LastWorkingDay,
                IsRequired = true
            },
            new()
            {
                Id = _store.AllocateNextId("offboarding_tasks"),
                OffboardingId = record.Id,
                Title = "Manager handover & knowledge transfer",
                Description = "Complete documentation handover and reassign active responsibilities.",
                Category = OffboardingClearanceCategory.Manager,
                AssignedToEmployeeId = emp.ManagerId,
                AssignedToName = emp.ManagerName,
                DueDate = record.LastWorkingDay.AddDays(-2),
                IsRequired = true
            },
            new()
            {
                Id = _store.AllocateNextId("offboarding_tasks"),
                OffboardingId = record.Id,
                Title = "Exit documents & NDA/relieving letter acknowledgement",
                Description = "Prepare experience letter and verify signed confidentiality acknowledgment.",
                Category = OffboardingClearanceCategory.Documents,
                DueDate = record.LastWorkingDay,
                IsRequired = true
            },
            new()
            {
                Id = _store.AllocateNextId("offboarding_tasks"),
                OffboardingId = record.Id,
                Title = "Conduct HR exit interview",
                Description = "Record employee feedback and rehire eligibility.",
                Category = OffboardingClearanceCategory.HR,
                DueDate = record.LastWorkingDay.AddDays(-1),
                IsRequired = false
            }
        };

        _tasks.InsertMany(defaults);
    }

    private OffboardingRecordViewModel EnrichViewModel(OffboardingRecord r, List<OffboardingTask> allTasks)
    {
        var emp = _store.GetEmployeeById(r.EmployeeId);
        var taskList = allTasks.Where(t => t.OffboardingId == r.Id).ToList();
        return new OffboardingRecordViewModel
        {
            Id = r.Id,
            EmployeeId = r.EmployeeId,
            EmployeeName = emp?.FullName ?? $"Employee #{r.EmployeeId}",
            EmployeeCode = emp?.EmployeeCode ?? "—",
            EmployeeEmail = emp?.Email ?? "—",
            DepartmentName = emp?.DepartmentName ?? "—",
            JobTitle = emp?.JobTitle ?? "—",
            ManagerName = emp?.ManagerName,
            Type = r.Type,
            ResignationDate = r.ResignationDate,
            LastWorkingDay = r.LastWorkingDay,
            NoticePeriodDays = r.NoticePeriodDays,
            Reason = r.Reason,
            Notes = r.Notes,
            Status = r.Status,
            ClearancePercent = r.ClearancePercent,
            SettlementStatus = r.SettlementStatus,
            FinalSettlementAmount = r.FinalSettlementAmount,
            AccountDeactivated = r.AccountDeactivated,
            AccountDeactivatedAtUtc = r.AccountDeactivatedAtUtc,
            ApprovalInstanceId = r.ApprovalInstanceId,
            ExitInterview = r.ExitInterview,
            RejectionReason = r.RejectionReason,
            CreatedByUserId = r.CreatedByUserId,
            CreatedAtUtc = r.CreatedAtUtc,
            UpdatedAtUtc = r.UpdatedAtUtc,
            ApprovedAtUtc = r.ApprovedAtUtc,
            CompletedAtUtc = r.CompletedAtUtc,
            TotalTasks = taskList.Count,
            CompletedTasks = taskList.Count(t => t.Status == OffboardingTaskStatus.Completed)
        };
    }
}

