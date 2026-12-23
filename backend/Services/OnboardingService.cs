using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace HrManagement.Backend.Services;

public sealed class OnboardingService
{
    private readonly HrDataStore _store;
    private readonly ApprovalWorkflowService _workflowService;
    private readonly PlatformModulesService _platformService;
    private readonly IMongoCollection<OnboardingRecord> _records;
    private readonly IMongoCollection<OnboardingTask> _tasks;

    public OnboardingService(
        IOptions<MongoDbSettings> options,
        HrDataStore store,
        ApprovalWorkflowService workflowService,
        PlatformModulesService platformService)
    {
        _store = store;
        _workflowService = workflowService;
        _platformService = platformService;
        var client = new MongoClient(options.Value.ConnectionString);
        var db = client.GetDatabase(options.Value.DatabaseName);

        _records = db.GetCollection<OnboardingRecord>("onboarding_records");
        _tasks = db.GetCollection<OnboardingTask>("onboarding_tasks");

        EnsureIndexes();
    }

    private void EnsureIndexes()
    {
        try
        {
            _records.Indexes.CreateOne(new CreateIndexModel<OnboardingRecord>(
                Builders<OnboardingRecord>.IndexKeys.Ascending(r => r.Email),
                new CreateIndexOptions { Name = "ix_onboarding_email" }));
            _records.Indexes.CreateOne(new CreateIndexModel<OnboardingRecord>(
                Builders<OnboardingRecord>.IndexKeys.Ascending(r => r.Status).Ascending(r => r.JoiningDate),
                new CreateIndexOptions { Name = "ix_onboarding_status_joining" }));
            _records.Indexes.CreateOne(new CreateIndexModel<OnboardingRecord>(
                Builders<OnboardingRecord>.IndexKeys.Ascending(r => r.ManagerId),
                new CreateIndexOptions { Name = "ix_onboarding_manager" }));
            _tasks.Indexes.CreateOne(new CreateIndexModel<OnboardingTask>(
                Builders<OnboardingTask>.IndexKeys.Ascending(t => t.OnboardingId).Ascending(t => t.Status),
                new CreateIndexOptions { Name = "ix_onboarding_tasks_parent" }));
        }
        catch { }
    }

    public bool CanAccessRecord(OnboardingRecord record, int userId, string roleCode, bool canManage)
    {
        if (canManage) return true;

        var user = _store.FindUserById(userId);
        if (user is not null)
        {
            if (string.Equals(user.Email, record.Email, StringComparison.OrdinalIgnoreCase))
                return true;
            var ownEmpId = user.EmployeeId ?? _store.FindEmployeeByEmail(user.Email)?.Id;
            if (ownEmpId.HasValue && record.CreatedEmployeeId == ownEmpId.Value)
                return true;
        }

        var scoped = _store.GetScopedEmployeeIds(userId, roleCode);
        if (scoped is null) return true;

        if (record.ManagerId.HasValue && scoped.Contains(record.ManagerId.Value))
            return true;

        var hasAssignedTask = _tasks
            .Find(t => t.OnboardingId == record.Id && t.AssignedToEmployeeId != null)
            .ToList()
            .Any(t => scoped.Contains(t.AssignedToEmployeeId!.Value));

        return hasAssignedTask;
    }

    public List<OnboardingRecordViewModel> GetRecords(
        int userId,
        string roleCode,
        bool canManage,
        OnboardingStatus? status = null,
        int? departmentId = null,
        string? search = null)
    {
        var filter = FilterDefinition<OnboardingRecord>.Empty;
        if (status.HasValue)
            filter &= Builders<OnboardingRecord>.Filter.Eq(r => r.Status, status.Value);
        if (departmentId.HasValue)
            filter &= Builders<OnboardingRecord>.Filter.Eq(r => r.DepartmentId, departmentId.Value);

        var items = _records.Find(filter).SortByDescending(r => r.CreatedAtUtc).ToList();
        if (!canManage)
        {
            items = items.Where(r => CanAccessRecord(r, userId, roleCode, false)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLowerInvariant();
            items = items.Where(r =>
                r.FirstName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.LastName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Email.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.JobTitle.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var departments = _store.GetDepartments().ToDictionary(d => d.Id, d => d.Name);
        var recordIds = items.Select(r => r.Id).ToHashSet();
        var allTasks = _tasks.Find(Builders<OnboardingTask>.Filter.In(t => t.OnboardingId, recordIds)).ToList();

        return items.Select(r => EnrichViewModel(r, departments, allTasks)).ToList();
    }

    public OnboardingDashboardSummary GetSummary(int userId, string roleCode, bool canManage)
    {
        var list = GetRecords(userId, roleCode, canManage);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var next30 = today.AddDays(30);

        return new OnboardingDashboardSummary
        {
            TotalRecords = list.Count,
            DraftCount = list.Count(r => r.Status == OnboardingStatus.Draft),
            PendingApprovalCount = list.Count(r => r.Status == OnboardingStatus.PendingApproval),
            InProgressCount = list.Count(r => r.Status is OnboardingStatus.Approved or OnboardingStatus.InProgress),
            CompletedCount = list.Count(r => r.Status == OnboardingStatus.Completed),
            UpcomingJoinersNext30Days = list.Count(r =>
                r.Status is not OnboardingStatus.Completed and not OnboardingStatus.Cancelled and not OnboardingStatus.Rejected &&
                r.JoiningDate >= today && r.JoiningDate <= next30),
            AverageCompletionPercent = list.Count == 0
                ? 0
                : (int)Math.Round(list.Average(r => r.CompletionPercent))
        };
    }

    public OnboardingRecord? GetRecordById(int id) =>
        _records.Find(r => r.Id == id).FirstOrDefault();

    public OnboardingTask? GetTaskById(int onboardingId, int taskId) =>
        _tasks.Find(t => t.Id == taskId && t.OnboardingId == onboardingId).FirstOrDefault();

    public OnboardingDetailViewModel? GetDetail(int id)
    {
        var record = GetRecordById(id);
        if (record is null) return null;

        var departments = _store.GetDepartments().ToDictionary(d => d.Id, d => d.Name);
        var tasks = _tasks.Find(t => t.OnboardingId == id)
            .SortBy(t => t.Category)
            .ThenBy(t => t.Id)
            .ToList();

        var docs = record.DocumentIds
            .Select(docId => _platformService.GetDocumentById(docId))
            .Where(d => d is not null)
            .Cast<DocumentMetadata>()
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

        return new OnboardingDetailViewModel
        {
            Record = EnrichViewModel(record, departments, tasks),
            Tasks = tasks,
            Documents = docs,
            ApprovalInstance = instance,
            ApprovalActions = actions
        };
    }

    public (OnboardingRecord? Record, string? Error, int StatusCode) Create(CreateOnboardingRequest req, int actorUserId)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (_store.GetDepartmentById(req.DepartmentId) is null)
            return (null, "Selected department does not exist.", 400);

        if (req.ManagerId.HasValue && _store.GetEmployeeById(req.ManagerId.Value) is null)
            return (null, "Selected manager does not exist.", 400);

        if (_store.FindEmployeeByEmail(email) is not null)
            return (null, $"An employee with email '{email}' already exists.", 409);

        var activeExisting = _records.Find(r =>
            r.Email == email &&
            r.Status != OnboardingStatus.Cancelled &&
            r.Status != OnboardingStatus.Rejected).FirstOrDefault();
        if (activeExisting is not null)
            return (null, $"An active onboarding record already exists for '{email}'.", 409);

        var record = new OnboardingRecord
        {
            Id = _store.AllocateNextId("onboarding_records"),
            FirstName = req.FirstName.Trim(),
            LastName = req.LastName.Trim(),
            Email = email,
            PersonalEmail = req.PersonalEmail.Trim(),
            Phone = req.Phone.Trim(),
            DateOfBirth = req.DateOfBirth,
            JobTitle = req.JobTitle.Trim(),
            DepartmentId = req.DepartmentId,
            DesignationId = req.DesignationId,
            ManagerId = req.ManagerId,
            EmploymentType = req.EmploymentType,
            Location = string.IsNullOrWhiteSpace(req.Location) ? "Headquarters" : req.Location.Trim(),
            Country = string.IsNullOrWhiteSpace(req.Country) ? "United States" : req.Country.Trim(),
            PayrollCurrency = string.IsNullOrWhiteSpace(req.PayrollCurrency) ? "USD" : req.PayrollCurrency.Trim().ToUpperInvariant(),
            JoiningDate = req.JoiningDate,
            OfferedSalary = req.OfferedSalary,
            Status = OnboardingStatus.Draft,
            CompletionPercent = 0,
            Notes = req.Notes.Trim(),
            CreatedByUserId = actorUserId,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        _records.InsertOne(record);

        if (req.SeedDefaultChecklist)
        {
            SeedDefaultTasks(record);
            RecalculateProgress(record.Id);
            record = GetRecordById(record.Id) ?? record;
        }

        return (record, null, 201);
    }

    public (OnboardingRecord? Record, string? Error, int StatusCode) Update(int id, UpdateOnboardingRequest req)
    {
        var existing = GetRecordById(id);
        if (existing is null) return (null, "Onboarding record not found.", 404);
        if (existing.Status is OnboardingStatus.Completed or OnboardingStatus.Cancelled)
            return (null, $"Cannot edit an onboarding record in '{existing.Status}' status.", 409);

        if (_store.GetDepartmentById(req.DepartmentId) is null)
            return (null, "Selected department does not exist.", 400);
        if (req.ManagerId.HasValue && _store.GetEmployeeById(req.ManagerId.Value) is null)
            return (null, "Selected manager does not exist.", 400);

        var updated = _records.FindOneAndUpdate(
            r => r.Id == id,
            Builders<OnboardingRecord>.Update
                .Set(r => r.FirstName, req.FirstName.Trim())
                .Set(r => r.LastName, req.LastName.Trim())
                .Set(r => r.PersonalEmail, req.PersonalEmail.Trim())
                .Set(r => r.Phone, req.Phone.Trim())
                .Set(r => r.DateOfBirth, req.DateOfBirth)
                .Set(r => r.JobTitle, req.JobTitle.Trim())
                .Set(r => r.DepartmentId, req.DepartmentId)
                .Set(r => r.DesignationId, req.DesignationId)
                .Set(r => r.ManagerId, req.ManagerId)
                .Set(r => r.EmploymentType, req.EmploymentType)
                .Set(r => r.Location, string.IsNullOrWhiteSpace(req.Location) ? "Headquarters" : req.Location.Trim())
                .Set(r => r.Country, string.IsNullOrWhiteSpace(req.Country) ? "United States" : req.Country.Trim())
                .Set(r => r.PayrollCurrency, string.IsNullOrWhiteSpace(req.PayrollCurrency) ? "USD" : req.PayrollCurrency.Trim().ToUpperInvariant())
                .Set(r => r.JoiningDate, req.JoiningDate)
                .Set(r => r.OfferedSalary, req.OfferedSalary)
                .Set(r => r.Notes, req.Notes.Trim())
                .Set(r => r.UpdatedAtUtc, DateTime.UtcNow),
            new FindOneAndUpdateOptions<OnboardingRecord> { ReturnDocument = ReturnDocument.After });

        return (updated, null, 200);
    }

    public (OnboardingRecord? Record, string? Error, int StatusCode) SubmitForApproval(int id, int actorUserId)
    {
        var existing = GetRecordById(id);
        if (existing is null) return (null, "Onboarding record not found.", 404);
        if (existing.Status is not OnboardingStatus.Draft and not OnboardingStatus.Rejected)
            return (null, $"Only Draft or Rejected onboarding records can be submitted for approval (current: {existing.Status}).", 409);

        var instance = _workflowService.StartInstance(
            module: "Onboarding",
            entityType: "OnboardingRecord",
            entityId: existing.Id,
            requesterEmployeeId: existing.ManagerId,
            requesterUserId: actorUserId,
            departmentId: existing.DepartmentId);

        var updated = _records.FindOneAndUpdate(
            r => r.Id == id && (r.Status == OnboardingStatus.Draft || r.Status == OnboardingStatus.Rejected),
            Builders<OnboardingRecord>.Update
                .Set(r => r.Status, OnboardingStatus.PendingApproval)
                .Set(r => r.ApprovalInstanceId, instance?.Id)
                .Set(r => r.RejectionReason, null)
                .Set(r => r.UpdatedAtUtc, DateTime.UtcNow),
            new FindOneAndUpdateOptions<OnboardingRecord> { ReturnDocument = ReturnDocument.After });

        if (updated is null) return (null, "Onboarding status changed concurrently. Please refresh and retry.", 409);
        return (updated, null, 200);
    }

    public (OnboardingRecord? Record, string? Error, int StatusCode) Review(
        int id,
        ReviewOnboardingRequest req,
        int actorUserId,
        string actorEmail,
        string actorRole)
    {
        var existing = GetRecordById(id);
        if (existing is null) return (null, "Onboarding record not found.", 404);
        if (existing.Status != OnboardingStatus.PendingApproval)
            return (null, $"Only PendingApproval records can be reviewed (current: {existing.Status}).", 409);

        if (req.Action is not ApprovalActionType.Approved and not ApprovalActionType.Rejected)
            return (null, "Only Approved or Rejected actions are valid for onboarding review.", 400);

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

            // If multi-step workflow is still pending another step, keep PendingApproval
            if (instance is not null && instance.Status == ApprovalInstanceStatus.Pending)
            {
                return (existing, null, 200);
            }
        }

        var nextStatus = req.Action == ApprovalActionType.Approved
            ? OnboardingStatus.InProgress
            : OnboardingStatus.Rejected;

        var update = Builders<OnboardingRecord>.Update
            .Set(r => r.Status, nextStatus)
            .Set(r => r.UpdatedAtUtc, DateTime.UtcNow);

        if (nextStatus == OnboardingStatus.InProgress)
        {
            update = update.Set(r => r.ApprovedAtUtc, DateTime.UtcNow).Set(r => r.RejectionReason, null);
        }
        else
        {
            update = update.Set(r => r.RejectionReason, req.Comment?.Trim());
        }

        var updated = _records.FindOneAndUpdate(
            r => r.Id == id && r.Status == OnboardingStatus.PendingApproval,
            update,
            new FindOneAndUpdateOptions<OnboardingRecord> { ReturnDocument = ReturnDocument.After });

        if (updated is null) return (null, "Onboarding status changed concurrently.", 409);
        return (updated, null, 200);
    }

    public (OnboardingTask? Task, string? Error, int StatusCode) AddTask(int onboardingId, CreateOnboardingTaskRequest req)
    {
        var record = GetRecordById(onboardingId);
        if (record is null) return (null, "Onboarding record not found.", 404);
        if (record.Status is OnboardingStatus.Completed or OnboardingStatus.Cancelled)
            return (null, $"Cannot add tasks to a {record.Status} onboarding record.", 409);

        string? assignedName = null;
        if (req.AssignedToEmployeeId.HasValue)
        {
            var emp = _store.GetEmployeeById(req.AssignedToEmployeeId.Value);
            if (emp is null) return (null, "Assigned employee does not exist.", 400);
            assignedName = emp.FullName;
        }

        var task = new OnboardingTask
        {
            Id = _store.AllocateNextId("onboarding_tasks"),
            OnboardingId = onboardingId,
            Title = req.Title.Trim(),
            Description = req.Description.Trim(),
            Category = req.Category,
            AssignedToEmployeeId = req.AssignedToEmployeeId,
            AssignedToName = assignedName,
            DueDate = req.DueDate ?? record.JoiningDate,
            Status = OnboardingTaskStatus.Pending,
            IsRequired = req.IsRequired,
            LinkedDocumentId = req.LinkedDocumentId,
            CreatedAtUtc = DateTime.UtcNow
        };

        _tasks.InsertOne(task);
        RecalculateProgress(onboardingId);
        return (task, null, 201);
    }

    public (OnboardingTask? Task, int CompletionPercent, string? Error, int StatusCode) UpdateTaskStatus(
        int onboardingId,
        int taskId,
        UpdateOnboardingTaskStatusRequest req,
        int actorUserId)
    {
        var record = GetRecordById(onboardingId);
        if (record is null) return (null, 0, "Onboarding record not found.", 404);
        if (record.Status is OnboardingStatus.Completed or OnboardingStatus.Cancelled)
            return (null, record.CompletionPercent, $"Cannot modify tasks for a {record.Status} onboarding record.", 409);

        var update = Builders<OnboardingTask>.Update
            .Set(t => t.Status, req.Status)
            .Set(t => t.CompletedAtUtc, req.Status == OnboardingTaskStatus.Completed ? DateTime.UtcNow : null)
            .Set(t => t.CompletedByUserId, req.Status == OnboardingTaskStatus.Completed ? actorUserId : null);

        if (req.LinkedDocumentId.HasValue)
        {
            update = update.Set(t => t.LinkedDocumentId, req.LinkedDocumentId.Value);
        }

        var updated = _tasks.FindOneAndUpdate(
            t => t.Id == taskId && t.OnboardingId == onboardingId,
            update,
            new FindOneAndUpdateOptions<OnboardingTask> { ReturnDocument = ReturnDocument.After });

        if (updated is null) return (null, record.CompletionPercent, "Onboarding task not found.", 404);

        var percent = RecalculateProgress(onboardingId);
        return (updated, percent, null, 200);
    }

    public (bool Deleted, int CompletionPercent, string? Error, int StatusCode) DeleteTask(int onboardingId, int taskId)
    {
        var record = GetRecordById(onboardingId);
        if (record is null) return (false, 0, "Onboarding record not found.", 404);
        if (record.Status is OnboardingStatus.Completed or OnboardingStatus.Cancelled)
            return (false, record.CompletionPercent, $"Cannot delete tasks from a {record.Status} onboarding record.", 409);

        var result = _tasks.DeleteOne(t => t.Id == taskId && t.OnboardingId == onboardingId);
        if (result.DeletedCount == 0)
            return (false, record.CompletionPercent, "Onboarding task not found.", 404);

        var percent = RecalculateProgress(onboardingId);
        return (true, percent, null, 200);
    }

    public (OnboardingRecord? Record, string? Error, int StatusCode) LinkDocument(int onboardingId, int documentId)
    {
        var record = GetRecordById(onboardingId);
        if (record is null) return (null, "Onboarding record not found.", 404);

        var doc = _platformService.GetDocumentById(documentId);
        if (doc is null) return (null, "Document not found.", 404);

        var updated = _records.FindOneAndUpdate(
            r => r.Id == onboardingId,
            Builders<OnboardingRecord>.Update
                .AddToSet(r => r.DocumentIds, documentId)
                .Set(r => r.UpdatedAtUtc, DateTime.UtcNow),
            new FindOneAndUpdateOptions<OnboardingRecord> { ReturnDocument = ReturnDocument.After });

        return (updated, null, 200);
    }

    public (OnboardingRecord? Record, EmployeeViewModel? Employee, string? Error, int StatusCode) CompleteAndCreateEmployee(int id)
    {
        var existing = GetRecordById(id);
        if (existing is null) return (null, null, "Onboarding record not found.", 404);

        if (existing.CreatedEmployeeId.HasValue || existing.Status == OnboardingStatus.Completed)
            return (null, null, "Onboarding is already completed and linked to an employee record.", 409);

        if (existing.Status is not OnboardingStatus.Approved and not OnboardingStatus.InProgress)
            return (null, null, $"Onboarding must be Approved or InProgress before creating an employee (current: {existing.Status}).", 409);

        // Ensure all required tasks are completed
        var incompleteRequired = _tasks.CountDocuments(t =>
            t.OnboardingId == id &&
            t.IsRequired &&
            t.Status != OnboardingTaskStatus.Completed);
        if (incompleteRequired > 0)
            return (null, null, $"There are {incompleteRequired} required onboarding task(s) still incomplete.", 400);

        // Duplicate email safeguard before creating employee
        if (_store.FindEmployeeByEmail(existing.Email) is not null)
            return (null, null, $"Cannot create duplicate employee: email '{existing.Email}' already exists.", 409);

        // Atomically claim the record for completion (prevents concurrent duplicate creation)
        var claimed = _records.FindOneAndUpdate(
            r => r.Id == id &&
                 r.CreatedEmployeeId == null &&
                 (r.Status == OnboardingStatus.Approved || r.Status == OnboardingStatus.InProgress),
            Builders<OnboardingRecord>.Update
                .Set(r => r.Status, OnboardingStatus.Completed)
                .Set(r => r.CompletionPercent, 100)
                .Set(r => r.CompletedAtUtc, DateTime.UtcNow)
                .Set(r => r.UpdatedAtUtc, DateTime.UtcNow),
            new FindOneAndUpdateOptions<OnboardingRecord> { ReturnDocument = ReturnDocument.After });

        if (claimed is null)
            return (null, null, "Onboarding record was already completed or modified concurrently.", 409);

        var (employee, createError) = _store.CreateEmployee(new EmployeeRequest
        {
            FirstName = existing.FirstName,
            LastName = existing.LastName,
            Email = existing.Email,
            PersonalEmail = existing.PersonalEmail,
            Phone = existing.Phone,
            DateOfBirth = existing.DateOfBirth,
            JobTitle = existing.JobTitle,
            DepartmentId = existing.DepartmentId,
            DesignationId = existing.DesignationId,
            ManagerId = existing.ManagerId,
            EmploymentType = existing.EmploymentType,
            Location = existing.Location,
            Country = existing.Country,
            PayrollCurrency = existing.PayrollCurrency,
            HireDate = existing.JoiningDate,
            Salary = existing.OfferedSalary,
            Status = EmployeeStatus.Probation
        });

        if (createError is not null || employee is null)
        {
            // Roll back status claim if employee creation failed
            _records.UpdateOne(
                r => r.Id == id && r.CreatedEmployeeId == null,
                Builders<OnboardingRecord>.Update
                    .Set(r => r.Status, existing.Status)
                    .Set(r => r.CompletedAtUtc, null)
                    .Set(r => r.UpdatedAtUtc, DateTime.UtcNow));
            RecalculateProgress(id);
            return (null, null, createError ?? "Failed to create employee record.", 409);
        }

        var finalized = _records.FindOneAndUpdate(
            r => r.Id == id,
            Builders<OnboardingRecord>.Update
                .Set(r => r.CreatedEmployeeId, employee.Id)
                .Set(r => r.UpdatedAtUtc, DateTime.UtcNow),
            new FindOneAndUpdateOptions<OnboardingRecord> { ReturnDocument = ReturnDocument.After });

        return (finalized, employee, null, 200);
    }

    private int RecalculateProgress(int onboardingId)
    {
        var tasks = _tasks.Find(t => t.OnboardingId == onboardingId).ToList();
        var percent = tasks.Count == 0
            ? 0
            : (int)Math.Round(tasks.Count(t => t.Status == OnboardingTaskStatus.Completed) * 100.0 / tasks.Count);

        _records.UpdateOne(
            r => r.Id == onboardingId,
            Builders<OnboardingRecord>.Update
                .Set(r => r.CompletionPercent, percent)
                .Set(r => r.UpdatedAtUtc, DateTime.UtcNow));

        return percent;
    }

    private void SeedDefaultTasks(OnboardingRecord record)
    {
        string? managerName = null;
        if (record.ManagerId.HasValue)
        {
            managerName = _store.GetEmployeeById(record.ManagerId.Value)?.FullName;
        }

        var defaults = new List<OnboardingTask>
        {
            new()
            {
                Id = _store.AllocateNextId("onboarding_tasks"),
                OnboardingId = record.Id,
                Title = "Collect signed offer letter & ID verification",
                Description = "Upload signed offer letter and government-issued ID documents.",
                Category = OnboardingTaskCategory.Documents,
                DueDate = record.JoiningDate.AddDays(-2),
                IsRequired = true
            },
            new()
            {
                Id = _store.AllocateNextId("onboarding_tasks"),
                OnboardingId = record.Id,
                Title = "Provision corporate email & system accounts",
                Description = "Create email, SSO access, and department tool permissions.",
                Category = OnboardingTaskCategory.IT,
                DueDate = record.JoiningDate,
                IsRequired = true
            },
            new()
            {
                Id = _store.AllocateNextId("onboarding_tasks"),
                OnboardingId = record.Id,
                Title = "Allocate laptop & office access badge",
                Description = "Assign hardware from Asset Management and verify handover.",
                Category = OnboardingTaskCategory.IT,
                DueDate = record.JoiningDate,
                IsRequired = true
            },
            new()
            {
                Id = _store.AllocateNextId("onboarding_tasks"),
                OnboardingId = record.Id,
                Title = "HR policy & benefits orientation",
                Description = "Complete handbook acknowledgement, payroll setup, and leave policy briefing.",
                Category = OnboardingTaskCategory.HR,
                DueDate = record.JoiningDate.AddDays(3),
                IsRequired = true
            },
            new()
            {
                Id = _store.AllocateNextId("onboarding_tasks"),
                OnboardingId = record.Id,
                Title = "Manager welcome & 30-60-90 day goals",
                Description = "Schedule intro meeting with team and align on initial goals.",
                Category = OnboardingTaskCategory.Manager,
                AssignedToEmployeeId = record.ManagerId,
                AssignedToName = managerName,
                DueDate = record.JoiningDate.AddDays(7),
                IsRequired = false
            }
        };

        _tasks.InsertMany(defaults);
    }

    private OnboardingRecordViewModel EnrichViewModel(
        OnboardingRecord r,
        Dictionary<int, string> departments,
        List<OnboardingTask> allTasks)
    {
        var taskList = allTasks.Where(t => t.OnboardingId == r.Id).ToList();
        return new OnboardingRecordViewModel
        {
            Id = r.Id,
            FirstName = r.FirstName,
            LastName = r.LastName,
            Email = r.Email,
            PersonalEmail = r.PersonalEmail,
            Phone = r.Phone,
            DateOfBirth = r.DateOfBirth,
            JobTitle = r.JobTitle,
            DepartmentId = r.DepartmentId,
            DepartmentName = departments.GetValueOrDefault(r.DepartmentId, "—"),
            DesignationId = r.DesignationId,
            ManagerId = r.ManagerId,
            ManagerName = r.ManagerId.HasValue ? _store.GetEmployeeById(r.ManagerId.Value)?.FullName : null,
            EmploymentType = r.EmploymentType,
            Location = r.Location,
            Country = r.Country,
            PayrollCurrency = r.PayrollCurrency,
            JoiningDate = r.JoiningDate,
            OfferedSalary = r.OfferedSalary,
            Status = r.Status,
            CompletionPercent = r.CompletionPercent,
            ApprovalInstanceId = r.ApprovalInstanceId,
            CreatedEmployeeId = r.CreatedEmployeeId,
            DocumentIds = r.DocumentIds,
            Notes = r.Notes,
            RejectionReason = r.RejectionReason,
            CreatedByUserId = r.CreatedByUserId,
            CreatedAtUtc = r.CreatedAtUtc,
            UpdatedAtUtc = r.UpdatedAtUtc,
            ApprovedAtUtc = r.ApprovedAtUtc,
            CompletedAtUtc = r.CompletedAtUtc,
            TotalTasks = taskList.Count,
            CompletedTasks = taskList.Count(t => t.Status == OnboardingTaskStatus.Completed)
        };
    }
}

