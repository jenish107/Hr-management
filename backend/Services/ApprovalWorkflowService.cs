using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace HrManagement.Backend.Services;

public sealed class ApprovalWorkflowService
{
    private readonly HrDataStore _store;
    private readonly IMongoCollection<ApprovalWorkflow> _workflows;
    private readonly IMongoCollection<ApprovalWorkflowStep> _steps;
    private readonly IMongoCollection<ApprovalInstance> _instances;
    private readonly IMongoCollection<ApprovalActionRecord> _actions;

    public ApprovalWorkflowService(IOptions<MongoDbSettings> options, HrDataStore store)
    {
        _store = store;
        var client = new MongoClient(options.Value.ConnectionString);
        var db = client.GetDatabase(options.Value.DatabaseName);

        _workflows = db.GetCollection<ApprovalWorkflow>("approval_workflows");
        _steps = db.GetCollection<ApprovalWorkflowStep>("approval_workflow_steps");
        _instances = db.GetCollection<ApprovalInstance>("approval_instances");
        _actions = db.GetCollection<ApprovalActionRecord>("approval_actions");

        SeedDefaultWorkflows();
        EnsureIndexes();
    }

    private void SeedDefaultWorkflows()
    {
        if (_workflows.CountDocuments(w => w.Module == "Leave") == 0)
        {
            var wf = new ApprovalWorkflow
            {
                Id = _store.AllocateNextId("approval_workflows"),
                Name = "Standard Leave Approval",
                Module = "Leave",
                Description = "Default multi-level leave approval: Team Leader → Manager → Admin / HR.",
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            };
            _workflows.InsertOne(wf);

            _steps.InsertMany([
                new ApprovalWorkflowStep
                {
                    Id = _store.AllocateNextId("approval_workflow_steps"),
                    WorkflowId = wf.Id,
                    StepOrder = 1,
                    Name = "Team Leader Review",
                    ApproverType = ApproverType.Role,
                    ApproverRole = UserRole.TeamLeader,
                    IsParallel = false,
                    IsRequired = true
                },
                new ApprovalWorkflowStep
                {
                    Id = _store.AllocateNextId("approval_workflow_steps"),
                    WorkflowId = wf.Id,
                    StepOrder = 2,
                    Name = "Manager Review",
                    ApproverType = ApproverType.Role,
                    ApproverRole = UserRole.Manager,
                    IsParallel = false,
                    IsRequired = true
                },
                new ApprovalWorkflowStep
                {
                    Id = _store.AllocateNextId("approval_workflow_steps"),
                    WorkflowId = wf.Id,
                    StepOrder = 3,
                    Name = "HR Final Approval",
                    ApproverType = ApproverType.Role,
                    ApproverRole = UserRole.HR,
                    IsParallel = false,
                    IsRequired = true
                }
            ]);
        }

        if (_workflows.CountDocuments(w => w.Module == "Onboarding") == 0)
        {
            var obWf = new ApprovalWorkflow
            {
                Id = _store.AllocateNextId("approval_workflows"),
                Name = "Standard Onboarding Approval",
                Module = "Onboarding",
                Description = "Default HR approval workflow for new hire onboarding records.",
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            };
            _workflows.InsertOne(obWf);

            _steps.InsertOne(new ApprovalWorkflowStep
            {
                Id = _store.AllocateNextId("approval_workflow_steps"),
                WorkflowId = obWf.Id,
                StepOrder = 1,
                Name = "HR Approval",
                ApproverType = ApproverType.Role,
                ApproverRole = UserRole.HR,
                IsParallel = false,
                IsRequired = true
            });
        }

        if (_workflows.CountDocuments(w => w.Module == "Offboarding") == 0)
        {
            var offWf = new ApprovalWorkflow
            {
                Id = _store.AllocateNextId("approval_workflows"),
                Name = "Standard Offboarding Approval",
                Module = "Offboarding",
                Description = "Default resignation approval: Manager Review → HR Final Approval.",
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            };
            _workflows.InsertOne(offWf);

            _steps.InsertMany([
                new ApprovalWorkflowStep
                {
                    Id = _store.AllocateNextId("approval_workflow_steps"),
                    WorkflowId = offWf.Id,
                    StepOrder = 1,
                    Name = "Manager Review",
                    ApproverType = ApproverType.Role,
                    ApproverRole = UserRole.Manager,
                    IsParallel = false,
                    IsRequired = true
                },
                new ApprovalWorkflowStep
                {
                    Id = _store.AllocateNextId("approval_workflow_steps"),
                    WorkflowId = offWf.Id,
                    StepOrder = 2,
                    Name = "HR Final Approval",
                    ApproverType = ApproverType.Role,
                    ApproverRole = UserRole.HR,
                    IsParallel = false,
                    IsRequired = true
                }
            ]);
        }
    }

    private void EnsureIndexes()
    {
        try
        {
            _steps.Indexes.CreateOne(new CreateIndexModel<ApprovalWorkflowStep>(
                Builders<ApprovalWorkflowStep>.IndexKeys.Ascending(s => s.WorkflowId).Ascending(s => s.StepOrder),
                new CreateIndexOptions { Name = "ix_wf_steps_wf_order" }));
            _instances.Indexes.CreateOne(new CreateIndexModel<ApprovalInstance>(
                Builders<ApprovalInstance>.IndexKeys.Ascending(i => i.Module).Ascending(i => i.EntityId),
                new CreateIndexOptions { Name = "ix_wf_instances_mod_entity" }));
            _actions.Indexes.CreateOne(new CreateIndexModel<ApprovalActionRecord>(
                Builders<ApprovalActionRecord>.IndexKeys.Ascending(a => a.InstanceId).Descending(a => a.TimestampUtc),
                new CreateIndexOptions { Name = "ix_wf_actions_instance" }));
        }
        catch { }
    }

    public List<ApprovalWorkflowViewModel> GetWorkflows(string? module = null)
    {
        var filter = string.IsNullOrWhiteSpace(module)
            ? FilterDefinition<ApprovalWorkflow>.Empty
            : Builders<ApprovalWorkflow>.Filter.Eq(w => w.Module, module.Trim());

        var wfs = _workflows.Find(filter).SortByDescending(w => w.Id).ToList();
        var allSteps = _steps.Find(FilterDefinition<ApprovalWorkflowStep>.Empty).SortBy(s => s.StepOrder).ToList();

        return wfs.Select(w => new ApprovalWorkflowViewModel
        {
            Id = w.Id,
            Name = w.Name,
            Module = w.Module,
            Description = w.Description,
            DepartmentId = w.DepartmentId,
            IsActive = w.IsActive,
            CreatedAtUtc = w.CreatedAtUtc,
            Steps = allSteps.Where(s => s.WorkflowId == w.Id).ToList()
        }).ToList();
    }

    public ApprovalWorkflowViewModel CreateWorkflow(CreateWorkflowRequest req)
    {
        var wf = new ApprovalWorkflow
        {
            Id = _store.AllocateNextId("approval_workflows"),
            Name = req.Name.Trim(),
            Module = req.Module.Trim(),
            Description = req.Description.Trim(),
            DepartmentId = req.DepartmentId,
            IsActive = req.IsActive,
            CreatedAtUtc = DateTime.UtcNow
        };
        _workflows.InsertOne(wf);

        var createdSteps = new List<ApprovalWorkflowStep>();
        foreach (var s in req.Steps.OrderBy(x => x.StepOrder))
        {
            var step = new ApprovalWorkflowStep
            {
                Id = _store.AllocateNextId("approval_workflow_steps"),
                WorkflowId = wf.Id,
                StepOrder = s.StepOrder,
                Name = s.Name.Trim(),
                ApproverType = s.ApproverType,
                ApproverRole = s.ApproverRole,
                ApproverUserId = s.ApproverUserId,
                IsParallel = s.IsParallel,
                IsRequired = s.IsRequired
            };
            _steps.InsertOne(step);
            createdSteps.Add(step);
        }

        return new ApprovalWorkflowViewModel
        {
            Id = wf.Id,
            Name = wf.Name,
            Module = wf.Module,
            Description = wf.Description,
            DepartmentId = wf.DepartmentId,
            IsActive = wf.IsActive,
            CreatedAtUtc = wf.CreatedAtUtc,
            Steps = createdSteps
        };
    }

    public ApprovalWorkflow? SetWorkflowActive(int workflowId, bool isActive)
    {
        return _workflows.FindOneAndUpdate(
            w => w.Id == workflowId,
            Builders<ApprovalWorkflow>.Update.Set(w => w.IsActive, isActive),
            new FindOneAndUpdateOptions<ApprovalWorkflow> { ReturnDocument = ReturnDocument.After });
    }

    public ApprovalInstance? StartInstance(
        string module,
        string entityType,
        int entityId,
        int? requesterEmployeeId,
        int? requesterUserId,
        int? departmentId = null)
    {
        var wf = _workflows.Find(w => w.Module == module && w.IsActive && (w.DepartmentId == departmentId || w.DepartmentId == null))
            .SortByDescending(w => w.DepartmentId)
            .FirstOrDefault();
        if (wf is null) return null;

        var steps = _steps.Find(s => s.WorkflowId == wf.Id).SortBy(s => s.StepOrder).ToList();
        if (steps.Count == 0) return null;

        var instance = new ApprovalInstance
        {
            Id = _store.AllocateNextId("approval_instances"),
            WorkflowId = wf.Id,
            WorkflowNameSnapshot = wf.Name,
            Module = module,
            EntityType = entityType,
            EntityId = entityId,
            RequesterEmployeeId = requesterEmployeeId,
            RequesterUserId = requesterUserId,
            CurrentStepOrder = steps.Min(s => s.StepOrder),
            Status = ApprovalInstanceStatus.Pending,
            StepSnapshots = steps.Select(s => new ApprovalStepSnapshot
            {
                StepOrder = s.StepOrder,
                Name = s.Name,
                ApproverType = s.ApproverType,
                ApproverRole = s.ApproverRole,
                ApproverUserId = s.ApproverUserId,
                IsParallel = s.IsParallel,
                IsRequired = s.IsRequired,
                StepStatus = ApprovalInstanceStatus.Pending
            }).ToList(),
            CreatedAtUtc = DateTime.UtcNow
        };
        _instances.InsertOne(instance);
        return instance;
    }

    public ApprovalInstance? GetInstanceById(int id) => _instances.Find(i => i.Id == id).FirstOrDefault();

    public List<ApprovalActionRecord> GetInstanceActions(int instanceId) =>
        _actions.Find(a => a.InstanceId == instanceId).SortBy(a => a.TimestampUtc).ToList();

    public (ApprovalInstance? Instance, string? Error, int StatusCode) PerformAction(
        int instanceId,
        ApprovalActionType action,
        int actorUserId,
        string actorEmail,
        string actorRole,
        string? comment)
    {
        var instance = _instances.Find(i => i.Id == instanceId).FirstOrDefault();
        if (instance is null) return (null, "Approval instance not found.", 404);
        if (instance.Status != ApprovalInstanceStatus.Pending)
        {
            return (null, $"Approval instance is already {instance.Status}.", 409);
        }

        var currentStep = instance.StepSnapshots.FirstOrDefault(s => s.StepOrder == instance.CurrentStepOrder);
        if (currentStep is null)
        {
            return (null, "No active workflow step found.", 400);
        }

        // Check duplicate approval across any already-completed step BEFORE role check so
        // an approver re-submitting on an already-approved item receives HTTP 409 Conflict.
        if (action == ApprovalActionType.Approved &&
            instance.StepSnapshots.Any(s => s.ApprovedByUserIds.Contains(actorUserId)))
        {
            return (null, "You have already approved a step on this approval instance.", 409);
        }

        if (currentStep.ApprovedByUserIds.Contains(actorUserId))
        {
            return (null, "You have already acted on this approval step.", 409);
        }

        // Authorization check: SuperAdmin or matching role/user
        var isSuperAdmin = string.Equals(actorRole, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase);
        var roleAllowed = currentStep.ApproverType == ApproverType.Role &&
                          currentStep.ApproverRole.HasValue &&
                          string.Equals(actorRole, currentStep.ApproverRole.Value.ToString(), StringComparison.OrdinalIgnoreCase);
        var userAllowed = currentStep.ApproverType == ApproverType.SpecificUser && currentStep.ApproverUserId == actorUserId;
        var hrOverride = string.Equals(actorRole, nameof(UserRole.HR), StringComparison.OrdinalIgnoreCase);

        if (action != ApprovalActionType.Cancelled && !isSuperAdmin && !roleAllowed && !userAllowed && !hrOverride)
        {
            return (null, $"Current step '{currentStep.Name}' requires {currentStep.ApproverRole?.ToString() ?? currentStep.ApproverType.ToString()} approval.", 403);
        }

        var now = DateTime.UtcNow;
        var nextStatus = instance.Status;
        var nextStepOrder = instance.CurrentStepOrder;
        DateTime? completedAt = null;

        switch (action)
        {
            case ApprovalActionType.Approved:
                currentStep.ApprovedByUserIds.Add(actorUserId);
                currentStep.StepStatus = ApprovalInstanceStatus.Approved;
                currentStep.CompletedAtUtc = now;

                var remaining = instance.StepSnapshots
                    .Where(s => s.StepOrder > instance.CurrentStepOrder && s.StepStatus == ApprovalInstanceStatus.Pending)
                    .OrderBy(s => s.StepOrder)
                    .ToList();

                // HR/SuperAdmin fast-track or normal sequential step progression
                if (remaining.Count == 0)
                {
                    nextStatus = ApprovalInstanceStatus.Approved;
                    completedAt = now;
                }
                else
                {
                    nextStepOrder = remaining[0].StepOrder;
                }
                break;

            case ApprovalActionType.Rejected:
                currentStep.StepStatus = ApprovalInstanceStatus.Rejected;
                currentStep.CompletedAtUtc = now;
                nextStatus = ApprovalInstanceStatus.Rejected;
                completedAt = now;
                break;

            case ApprovalActionType.SentBack:
                currentStep.StepStatus = ApprovalInstanceStatus.SentBack;
                nextStatus = ApprovalInstanceStatus.SentBack;
                break;

            case ApprovalActionType.Cancelled:
                nextStatus = ApprovalInstanceStatus.Cancelled;
                completedAt = now;
                break;
        }

        var filter = Builders<ApprovalInstance>.Filter.And(
            Builders<ApprovalInstance>.Filter.Eq(i => i.Id, instanceId),
            Builders<ApprovalInstance>.Filter.Eq(i => i.Status, ApprovalInstanceStatus.Pending),
            Builders<ApprovalInstance>.Filter.Eq(i => i.CurrentStepOrder, instance.CurrentStepOrder));

        var update = Builders<ApprovalInstance>.Update
            .Set(i => i.Status, nextStatus)
            .Set(i => i.CurrentStepOrder, nextStepOrder)
            .Set(i => i.StepSnapshots, instance.StepSnapshots)
            .Set(i => i.CompletedAtUtc, completedAt);

        var updated = _instances.FindOneAndUpdate(
            filter,
            update,
            new FindOneAndUpdateOptions<ApprovalInstance> { ReturnDocument = ReturnDocument.After });

        if (updated is null)
        {
            return (null, "Concurrent approval action detected. Please refresh and try again.", 409);
        }

        _actions.InsertOne(new ApprovalActionRecord
        {
            Id = _store.AllocateNextId("approval_actions"),
            InstanceId = instanceId,
            StepOrder = instance.CurrentStepOrder,
            Action = action,
            ActorUserId = actorUserId,
            ActorEmail = actorEmail,
            ActorRole = actorRole,
            Comment = comment?.Trim(),
            TimestampUtc = now
        });

        return (updated, null, 200);
    }
}

