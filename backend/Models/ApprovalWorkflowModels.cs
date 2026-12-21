using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

public enum ApproverType
{
    Role,
    ReportingManager,
    TeamLeader,
    SpecificUser
}

public enum ApprovalInstanceStatus
{
    Pending,
    Approved,
    Rejected,
    SentBack,
    Cancelled
}

public enum ApprovalActionType
{
    Approved,
    Rejected,
    SentBack,
    Cancelled
}

[BsonIgnoreExtraElements]
public class ApprovalWorkflow
{
    [BsonId]
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(40)]
    public string Module { get; set; } = "Leave";

    [StringLength(240)]
    public string Description { get; set; } = string.Empty;

    public int? DepartmentId { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

[BsonIgnoreExtraElements]
public class ApprovalWorkflowStep
{
    [BsonId]
    public int Id { get; set; }

    public int WorkflowId { get; set; }

    [Range(1, 20)]
    public int StepOrder { get; set; } = 1;

    [Required, StringLength(80)]
    public string Name { get; set; } = string.Empty;

    public ApproverType ApproverType { get; set; } = ApproverType.Role;

    public UserRole? ApproverRole { get; set; }

    public int? ApproverUserId { get; set; }

    public bool IsParallel { get; set; }

    public bool IsRequired { get; set; } = true;
}

[BsonIgnoreExtraElements]
public class ApprovalStepSnapshot
{
    public int StepOrder { get; set; }
    public string Name { get; set; } = string.Empty;
    public ApproverType ApproverType { get; set; }
    public UserRole? ApproverRole { get; set; }
    public int? ApproverUserId { get; set; }
    public bool IsParallel { get; set; }
    public bool IsRequired { get; set; } = true;
    public ApprovalInstanceStatus StepStatus { get; set; } = ApprovalInstanceStatus.Pending;
    public List<int> ApprovedByUserIds { get; set; } = [];
    public DateTime? CompletedAtUtc { get; set; }
}

[BsonIgnoreExtraElements]
public class ApprovalInstance
{
    [BsonId]
    public int Id { get; set; }

    public int WorkflowId { get; set; }
    public string WorkflowNameSnapshot { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public int EntityId { get; set; }
    public int? RequesterEmployeeId { get; set; }
    public int? RequesterUserId { get; set; }
    public int CurrentStepOrder { get; set; } = 1;
    public ApprovalInstanceStatus Status { get; set; } = ApprovalInstanceStatus.Pending;
    public List<ApprovalStepSnapshot> StepSnapshots { get; set; } = [];
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
}

[BsonIgnoreExtraElements]
public class ApprovalActionRecord
{
    [BsonId]
    public int Id { get; set; }

    public int InstanceId { get; set; }
    public int StepOrder { get; set; }
    public ApprovalActionType Action { get; set; }
    public int ActorUserId { get; set; }
    public string ActorEmail { get; set; } = string.Empty;
    public string ActorRole { get; set; } = string.Empty;
    public string? Comment { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}

public class WorkflowStepInput
{
    [Range(1, 20)]
    public int StepOrder { get; set; } = 1;
    [Required, StringLength(80)]
    public string Name { get; set; } = string.Empty;
    public ApproverType ApproverType { get; set; } = ApproverType.Role;
    public UserRole? ApproverRole { get; set; }
    public int? ApproverUserId { get; set; }
    public bool IsParallel { get; set; }
    public bool IsRequired { get; set; } = true;
}

public class CreateWorkflowRequest
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;
    [Required, StringLength(40)]
    public string Module { get; set; } = "Leave";
    [StringLength(240)]
    public string Description { get; set; } = string.Empty;
    public int? DepartmentId { get; set; }
    public bool IsActive { get; set; } = true;
    public List<WorkflowStepInput> Steps { get; set; } = [];
}

public class ApprovalWorkflowViewModel : ApprovalWorkflow
{
    public List<ApprovalWorkflowStep> Steps { get; set; } = [];
}

public class ApprovalActionRequest
{
    [Required]
    public ApprovalActionType Action { get; set; }
    [StringLength(240)]
    public string? Comment { get; set; }
}

