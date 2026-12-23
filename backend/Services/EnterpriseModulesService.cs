using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace HrManagement.Backend.Services;

public sealed class EnterpriseModulesService
{
    private readonly HrDataStore _store;
    private readonly ApprovalWorkflowService _workflowService;
    private readonly IMongoCollection<EmployeeGoal> _goals;
    private readonly IMongoCollection<PerformanceReview> _reviews;
    private readonly IMongoCollection<JobOpening> _jobs;
    private readonly IMongoCollection<CandidateRecord> _candidates;
    private readonly IMongoCollection<InterviewSchedule> _interviews;
    private readonly IMongoCollection<TrainingProgram> _programs;
    private readonly IMongoCollection<TrainingEnrollment> _enrollments;
    private readonly IMongoCollection<CompanyAsset> _assets;
    private readonly IMongoCollection<AssetAssignment> _assignments;
    private readonly IMongoCollection<ExpenseClaim> _expenses;

    public EnterpriseModulesService(
        IOptions<MongoDbSettings> options,
        HrDataStore store,
        ApprovalWorkflowService workflowService)
    {
        _store = store;
        _workflowService = workflowService;
        var client = new MongoClient(options.Value.ConnectionString);
        var db = client.GetDatabase(options.Value.DatabaseName);

        _goals = db.GetCollection<EmployeeGoal>("goals");
        _reviews = db.GetCollection<PerformanceReview>("performance_reviews");
        _jobs = db.GetCollection<JobOpening>("job_openings");
        _candidates = db.GetCollection<CandidateRecord>("candidates");
        _interviews = db.GetCollection<InterviewSchedule>("interviews");
        _programs = db.GetCollection<TrainingProgram>("training_programs");
        _enrollments = db.GetCollection<TrainingEnrollment>("training_enrollments");
        _assets = db.GetCollection<CompanyAsset>("assets");
        _assignments = db.GetCollection<AssetAssignment>("asset_assignments");
        _expenses = db.GetCollection<ExpenseClaim>("expense_claims");

        EnsureIndexes();
    }

    private void EnsureIndexes()
    {
        try
        {
            _assets.Indexes.CreateOne(new CreateIndexModel<CompanyAsset>(
                Builders<CompanyAsset>.IndexKeys.Ascending(a => a.SerialNumber),
                new CreateIndexOptions { Unique = true, Name = "ux_assets_serial" }));
            _enrollments.Indexes.CreateOne(new CreateIndexModel<TrainingEnrollment>(
                Builders<TrainingEnrollment>.IndexKeys.Ascending(e => e.ProgramId).Ascending(e => e.EmployeeId),
                new CreateIndexOptions { Unique = true, Name = "ux_training_prog_emp" }));
        }
        catch { }
    }

    // === Phase 8: Performance ===
    public List<EmployeeGoal> GetGoals(HashSet<int>? scopedIds) =>
        _goals.Find(FilterDefinition<EmployeeGoal>.Empty).SortByDescending(g => g.Id).ToList()
            .Where(g => scopedIds is null || scopedIds.Contains(g.EmployeeId)).ToList();

    public EmployeeGoal? GetGoalById(int id) =>
        _goals.Find(g => g.Id == id).FirstOrDefault();

    public EmployeeGoal CreateGoal(EmployeeGoal goal)
    {
        goal.Id = _store.AllocateNextId("goals");
        goal.CreatedAtUtc = DateTime.UtcNow;
        _goals.InsertOne(goal);
        return goal;
    }

    public EmployeeGoal? UpdateGoalProgress(int id, int progress, string status) =>
        _goals.FindOneAndUpdate(
            g => g.Id == id,
            Builders<EmployeeGoal>.Update.Set(g => g.ProgressPercent, Math.Clamp(progress, 0, 100)).Set(g => g.Status, status),
            new FindOneAndUpdateOptions<EmployeeGoal> { ReturnDocument = ReturnDocument.After });

    public List<PerformanceReview> GetReviews(HashSet<int>? scopedIds) =>
        _reviews.Find(FilterDefinition<PerformanceReview>.Empty).SortByDescending(r => r.Id).ToList()
            .Where(r => scopedIds is null || scopedIds.Contains(r.EmployeeId)).ToList();

    public PerformanceReview CreateReview(PerformanceReview review)
    {
        review.Id = _store.AllocateNextId("performance_reviews");
        review.CreatedAtUtc = DateTime.UtcNow;
        _reviews.InsertOne(review);
        return review;
    }

    // === Phase 9: Recruitment ===
    public List<JobOpening> GetJobs() => _jobs.Find(FilterDefinition<JobOpening>.Empty).SortByDescending(j => j.Id).ToList();

    public JobOpening CreateJob(JobOpening job)
    {
        job.Id = _store.AllocateNextId("job_openings");
        job.CreatedAtUtc = DateTime.UtcNow;
        _jobs.InsertOne(job);
        return job;
    }

    public List<CandidateRecord> GetCandidates(int? jobId = null)
    {
        var filter = jobId.HasValue ? Builders<CandidateRecord>.Filter.Eq(c => c.JobOpeningId, jobId.Value) : FilterDefinition<CandidateRecord>.Empty;
        return _candidates.Find(filter).SortByDescending(c => c.Id).ToList();
    }

    public CandidateRecord CreateCandidate(CandidateRecord c)
    {
        c.Id = _store.AllocateNextId("candidates");
        c.CreatedAtUtc = DateTime.UtcNow;
        _candidates.InsertOne(c);
        return c;
    }

    public CandidateRecord? UpdateCandidateStage(int id, CandidateStage stage) =>
        _candidates.FindOneAndUpdate(
            c => c.Id == id,
            Builders<CandidateRecord>.Update.Set(c => c.Stage, stage),
            new FindOneAndUpdateOptions<CandidateRecord> { ReturnDocument = ReturnDocument.After });

    public List<InterviewSchedule> GetInterviews() => _interviews.Find(FilterDefinition<InterviewSchedule>.Empty).SortByDescending(i => i.ScheduledAtUtc).ToList();

    public InterviewSchedule ScheduleInterview(InterviewSchedule interview)
    {
        interview.Id = _store.AllocateNextId("interviews");
        _interviews.InsertOne(interview);
        return interview;
    }

    // === Phase 10: Training ===
    public List<TrainingProgram> GetTrainingPrograms() => _programs.Find(FilterDefinition<TrainingProgram>.Empty).SortByDescending(p => p.Id).ToList();

    public TrainingProgram CreateTrainingProgram(TrainingProgram program)
    {
        program.Id = _store.AllocateNextId("training_programs");
        _programs.InsertOne(program);
        return program;
    }

    public List<TrainingEnrollment> GetEnrollments(HashSet<int>? scopedIds) =>
        _enrollments.Find(FilterDefinition<TrainingEnrollment>.Empty).SortByDescending(e => e.Id).ToList()
            .Where(e => scopedIds is null || scopedIds.Contains(e.EmployeeId)).ToList();

    public TrainingEnrollment? GetEnrollmentById(int id) =>
        _enrollments.Find(e => e.Id == id).FirstOrDefault();

    public (TrainingEnrollment? Enrollment, string? Error) EnrollEmployee(int programId, int employeeId, string employeeName)
    {
        if (_programs.CountDocuments(p => p.Id == programId) == 0) return (null, "Training program not found.");
        var e = new TrainingEnrollment
        {
            Id = _store.AllocateNextId("training_enrollments"),
            ProgramId = programId,
            EmployeeId = employeeId,
            EmployeeName = employeeName,
            Status = "Enrolled",
            CompletionPercent = 0,
            EnrolledAtUtc = DateTime.UtcNow
        };
        try { _enrollments.InsertOne(e); return (e, null); }
        catch (MongoWriteException) { return (null, "Employee is already enrolled in this program."); }
    }

    public TrainingEnrollment? CompleteEnrollment(int id, int percent, string? feedback)
    {
        var clamped = Math.Clamp(percent, 0, 100);
        var done = clamped >= 100;
        return _enrollments.FindOneAndUpdate(
            e => e.Id == id,
            Builders<TrainingEnrollment>.Update
                .Set(e => e.CompletionPercent, clamped)
                .Set(e => e.Status, done ? "Completed" : "InProgress")
                .Set(e => e.Feedback, feedback ?? string.Empty)
                .Set(e => e.CompletedAtUtc, done ? DateTime.UtcNow : null),
            new FindOneAndUpdateOptions<TrainingEnrollment> { ReturnDocument = ReturnDocument.After });
    }

    // === Phase 11: Assets ===
    public List<CompanyAsset> GetAssets(HashSet<int>? scopedIds = null) =>
        _assets.Find(FilterDefinition<CompanyAsset>.Empty).SortByDescending(a => a.Id).ToList()
            .Where(a => scopedIds is null || (a.AssignedToEmployeeId.HasValue && scopedIds.Contains(a.AssignedToEmployeeId.Value)))
            .ToList();

    public (CompanyAsset? Asset, string? Error) CreateAsset(CompanyAsset asset)
    {
        asset.Id = _store.AllocateNextId("assets");
        asset.SerialNumber = asset.SerialNumber.Trim().ToUpperInvariant();
        try { _assets.InsertOne(asset); return (asset, null); }
        catch (MongoWriteException) { return (null, $"Asset serial '{asset.SerialNumber}' already exists."); }
    }

    public (CompanyAsset? Asset, string? Error) AssignAssetAtomic(int assetId, int employeeId, string employeeName, string notes)
    {
        var updated = _assets.FindOneAndUpdate(
            a => a.Id == assetId && a.Status == AssetStatus.Available,
            Builders<CompanyAsset>.Update
                .Set(a => a.Status, AssetStatus.Assigned)
                .Set(a => a.AssignedToEmployeeId, employeeId)
                .Set(a => a.AssignedToName, employeeName),
            new FindOneAndUpdateOptions<CompanyAsset> { ReturnDocument = ReturnDocument.After });

        if (updated is null) return (null, "Asset is not available for assignment.");

        _assignments.InsertOne(new AssetAssignment
        {
            Id = _store.AllocateNextId("asset_assignments"),
            AssetId = assetId,
            EmployeeId = employeeId,
            EmployeeName = employeeName,
            AssignedAtUtc = DateTime.UtcNow,
            Notes = notes
        });
        return (updated, null);
    }

    public (CompanyAsset? Asset, string? Error) ReturnAssetAtomic(int assetId)
    {
        var updated = _assets.FindOneAndUpdate(
            a => a.Id == assetId && a.Status == AssetStatus.Assigned,
            Builders<CompanyAsset>.Update
                .Set(a => a.Status, AssetStatus.Available)
                .Set(a => a.AssignedToEmployeeId, null)
                .Set(a => a.AssignedToName, null),
            new FindOneAndUpdateOptions<CompanyAsset> { ReturnDocument = ReturnDocument.After });

        if (updated is null) return (null, "Asset is not currently assigned.");
        _assignments.UpdateOne(a => a.AssetId == assetId && a.ReturnedAtUtc == null,
            Builders<AssetAssignment>.Update.Set(a => a.ReturnedAtUtc, DateTime.UtcNow));
        return (updated, null);
    }

    // === Phase 12: Expenses ===
    public List<ExpenseClaim> GetExpenses(HashSet<int>? scopedIds) =>
        _expenses.Find(FilterDefinition<ExpenseClaim>.Empty).SortByDescending(e => e.CreatedAtUtc).ToList()
            .Where(e => scopedIds is null || scopedIds.Contains(e.EmployeeId)).ToList();

    public ExpenseClaim SubmitExpense(ExpenseClaim claim, int actorUserId)
    {
        claim.Id = _store.AllocateNextId("expense_claims");
        claim.Status = ExpenseStatus.Pending;
        claim.CreatedAtUtc = DateTime.UtcNow;
        var wf = _workflowService.StartInstance("Expense", "ExpenseClaim", claim.Id, claim.EmployeeId, actorUserId);
        claim.ApprovalInstanceId = wf?.Id;
        _expenses.InsertOne(claim);
        return claim;
    }

    public (ExpenseClaim? Claim, string? Error, int StatusCode) ReviewExpenseAtomic(int id, ExpenseStatus status, int reviewerUserId, string? comment)
    {
        var filter = Builders<ExpenseClaim>.Filter.And(
            Builders<ExpenseClaim>.Filter.Eq(e => e.Id, id),
            Builders<ExpenseClaim>.Filter.Eq(e => e.Status, ExpenseStatus.Pending));

        var updated = _expenses.FindOneAndUpdate(
            filter,
            Builders<ExpenseClaim>.Update
                .Set(e => e.Status, status)
                .Set(e => e.ReviewedByUserId, reviewerUserId)
                .Set(e => e.ReviewerComment, comment?.Trim())
                .Set(e => e.ReimbursedAtUtc, status == ExpenseStatus.Reimbursed ? DateTime.UtcNow : null),
            new FindOneAndUpdateOptions<ExpenseClaim> { ReturnDocument = ReturnDocument.After });

        if (updated is null)
        {
            var exists = _expenses.Find(e => e.Id == id).FirstOrDefault();
            return exists is null ? (null, null, 404) : (null, $"Expense claim is already {exists.Status}.", 409);
        }
        return (updated, null, 200);
    }
}

