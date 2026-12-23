using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

public enum OffboardingStatus
{
    Draft,
    PendingApproval,
    InProgress,
    ClearancePending,
    Completed,
    Rejected,
    Cancelled
}

public enum OffboardingType
{
    Resignation,
    Termination,
    Retirement,
    ContractEnd
}

public enum OffboardingClearanceCategory
{
    IT,
    Finance,
    HR,
    Documents,
    Manager
}

public enum OffboardingTaskStatus
{
    Pending,
    InProgress,
    Completed
}

public enum SettlementStatus
{
    Pending,
    Calculated,
    Approved,
    Paid
}

[BsonIgnoreExtraElements]
public class ExitInterviewData
{
    [Range(1, 5)]
    public int OverallExperienceRating { get; set; } = 3;

    [StringLength(500)]
    public string ReasonForLeaving { get; set; } = string.Empty;

    [StringLength(500)]
    public string LikesAboutCompany { get; set; } = string.Empty;

    [StringLength(500)]
    public string AreasForImprovement { get; set; } = string.Empty;

    public bool WouldRecommendCompany { get; set; }

    public bool EligibleForRehire { get; set; } = true;

    public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;

    public int RecordedByUserId { get; set; }
}

[BsonIgnoreExtraElements]
public class OffboardingRecord
{
    [BsonId]
    public int Id { get; set; }

    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    public OffboardingType Type { get; set; } = OffboardingType.Resignation;

    public DateOnly ResignationDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    public DateOnly LastWorkingDay { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(30));

    public int NoticePeriodDays { get; set; } = 30;

    [Required, StringLength(500)]
    public string Reason { get; set; } = string.Empty;

    [StringLength(500)]
    public string Notes { get; set; } = string.Empty;

    public OffboardingStatus Status { get; set; } = OffboardingStatus.Draft;

    public int ClearancePercent { get; set; }

    public SettlementStatus SettlementStatus { get; set; } = SettlementStatus.Pending;

    [Range(0, 10000000)]
    public decimal FinalSettlementAmount { get; set; }

    public bool AccountDeactivated { get; set; }

    public DateTime? AccountDeactivatedAtUtc { get; set; }

    public int? ApprovalInstanceId { get; set; }

    public ExitInterviewData? ExitInterview { get; set; }

    [StringLength(300)]
    public string? RejectionReason { get; set; }

    public int CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? ApprovedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }
}

[BsonIgnoreExtraElements]
public class OffboardingTask
{
    [BsonId]
    public int Id { get; set; }

    public int OffboardingId { get; set; }

    [Required, StringLength(120)]
    public string Title { get; set; } = string.Empty;

    [StringLength(300)]
    public string Description { get; set; } = string.Empty;

    public OffboardingClearanceCategory Category { get; set; } = OffboardingClearanceCategory.HR;

    public int? AssignedToEmployeeId { get; set; }

    [StringLength(120)]
    public string? AssignedToName { get; set; }

    public DateOnly? DueDate { get; set; }

    public OffboardingTaskStatus Status { get; set; } = OffboardingTaskStatus.Pending;

    public bool IsRequired { get; set; } = true;

    [StringLength(300)]
    public string? CompletionNotes { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public int? CompletedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class CreateOffboardingRequest
{
    public int? EmployeeId { get; set; }

    public OffboardingType Type { get; set; } = OffboardingType.Resignation;

    [Required]
    public DateOnly ResignationDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Required]
    public DateOnly LastWorkingDay { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(30));

    [Range(0, 365)]
    public int NoticePeriodDays { get; set; } = 30;

    [Required, StringLength(500)]
    public string Reason { get; set; } = string.Empty;

    [StringLength(500)]
    public string Notes { get; set; } = string.Empty;

    public bool SeedDefaultClearance { get; set; } = true;
}

public class UpdateOffboardingRequest
{
    [Required]
    public DateOnly LastWorkingDay { get; set; }

    [Range(0, 365)]
    public int NoticePeriodDays { get; set; } = 30;

    [Required, StringLength(500)]
    public string Reason { get; set; } = string.Empty;

    [StringLength(500)]
    public string Notes { get; set; } = string.Empty;

    public SettlementStatus? SettlementStatus { get; set; }

    [Range(0, 10000000)]
    public decimal? FinalSettlementAmount { get; set; }
}

public class CreateOffboardingTaskRequest
{
    [Required, StringLength(120)]
    public string Title { get; set; } = string.Empty;

    [StringLength(300)]
    public string Description { get; set; } = string.Empty;

    public OffboardingClearanceCategory Category { get; set; } = OffboardingClearanceCategory.HR;

    public int? AssignedToEmployeeId { get; set; }

    public DateOnly? DueDate { get; set; }

    public bool IsRequired { get; set; } = true;
}

public class UpdateOffboardingTaskStatusRequest
{
    [Required]
    public OffboardingTaskStatus Status { get; set; }

    [StringLength(300)]
    public string? CompletionNotes { get; set; }
}

public class ReviewOffboardingRequest
{
    [Required]
    public ApprovalActionType Action { get; set; }

    [StringLength(300)]
    public string? Comment { get; set; }
}

public class SaveExitInterviewRequest
{
    [Range(1, 5)]
    public int OverallExperienceRating { get; set; } = 3;

    [StringLength(500)]
    public string ReasonForLeaving { get; set; } = string.Empty;

    [StringLength(500)]
    public string LikesAboutCompany { get; set; } = string.Empty;

    [StringLength(500)]
    public string AreasForImprovement { get; set; } = string.Empty;

    public bool WouldRecommendCompany { get; set; }

    public bool EligibleForRehire { get; set; } = true;
}

public class CompleteOffboardingRequest
{
    public bool DeactivateAccount { get; set; } = true;

    public SettlementStatus? FinalSettlementStatus { get; set; }

    [Range(0, 10000000)]
    public decimal? FinalSettlementAmount { get; set; }
}

public class OffboardingRecordViewModel : OffboardingRecord
{
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeEmail { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string JobTitle { get; set; } = string.Empty;
    public string? ManagerName { get; set; }
    public int TotalTasks { get; set; }
    public int CompletedTasks { get; set; }
}

public class OffboardingDetailViewModel
{
    public OffboardingRecordViewModel Record { get; set; } = new();
    public List<OffboardingTask> Tasks { get; set; } = [];
    public ApprovalInstance? ApprovalInstance { get; set; }
    public List<ApprovalActionRecord> ApprovalActions { get; set; } = [];
}

public class OffboardingDashboardSummary
{
    public int TotalRecords { get; set; }
    public int DraftCount { get; set; }
    public int PendingApprovalCount { get; set; }
    public int ClearancePendingCount { get; set; }
    public int CompletedCount { get; set; }
    public int ExitsNext30Days { get; set; }
    public int AverageClearancePercent { get; set; }
}

