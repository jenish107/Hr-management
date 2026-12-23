using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

public enum OnboardingStatus
{
    Draft,
    PendingApproval,
    Approved,
    InProgress,
    Rejected,
    Completed,
    Cancelled
}

public enum OnboardingTaskCategory
{
    HR,
    IT,
    Documents,
    Manager,
    Orientation
}

public enum OnboardingTaskStatus
{
    Pending,
    InProgress,
    Completed
}

[BsonIgnoreExtraElements]
public class OnboardingRecord
{
    [BsonId]
    public int Id { get; set; }

    [Required, StringLength(60)]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(60)]
    public string LastName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [StringLength(120)]
    public string PersonalEmail { get; set; } = string.Empty;

    [StringLength(32)]
    public string Phone { get; set; } = string.Empty;

    public DateOnly? DateOfBirth { get; set; }

    [Required, StringLength(80)]
    public string JobTitle { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int DepartmentId { get; set; }

    public int? DesignationId { get; set; }

    public int? ManagerId { get; set; }

    public EmploymentType EmploymentType { get; set; } = EmploymentType.FullTime;

    [StringLength(80)]
    public string Location { get; set; } = "Headquarters";

    [StringLength(80)]
    public string Country { get; set; } = "United States";

    [StringLength(8)]
    public string PayrollCurrency { get; set; } = "USD";

    public DateOnly JoiningDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(7));

    [Range(0, 10000000)]
    public decimal OfferedSalary { get; set; }

    public OnboardingStatus Status { get; set; } = OnboardingStatus.Draft;

    public int CompletionPercent { get; set; }

    public int? ApprovalInstanceId { get; set; }

    public int? CreatedEmployeeId { get; set; }

    public List<int> DocumentIds { get; set; } = [];

    [StringLength(500)]
    public string Notes { get; set; } = string.Empty;

    [StringLength(300)]
    public string? RejectionReason { get; set; }

    public int CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? ApprovedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }
}

[BsonIgnoreExtraElements]
public class OnboardingTask
{
    [BsonId]
    public int Id { get; set; }

    public int OnboardingId { get; set; }

    [Required, StringLength(120)]
    public string Title { get; set; } = string.Empty;

    [StringLength(300)]
    public string Description { get; set; } = string.Empty;

    public OnboardingTaskCategory Category { get; set; } = OnboardingTaskCategory.HR;

    public int? AssignedToEmployeeId { get; set; }

    [StringLength(120)]
    public string? AssignedToName { get; set; }

    public DateOnly? DueDate { get; set; }

    public OnboardingTaskStatus Status { get; set; } = OnboardingTaskStatus.Pending;

    public bool IsRequired { get; set; } = true;

    public int? LinkedDocumentId { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public int? CompletedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class CreateOnboardingRequest
{
    [Required, StringLength(60)]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(60)]
    public string LastName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [StringLength(120)]
    public string PersonalEmail { get; set; } = string.Empty;

    [StringLength(32)]
    public string Phone { get; set; } = string.Empty;

    public DateOnly? DateOfBirth { get; set; }

    [Required, StringLength(80)]
    public string JobTitle { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int DepartmentId { get; set; }

    public int? DesignationId { get; set; }

    public int? ManagerId { get; set; }

    public EmploymentType EmploymentType { get; set; } = EmploymentType.FullTime;

    [StringLength(80)]
    public string Location { get; set; } = "Headquarters";

    [StringLength(80)]
    public string Country { get; set; } = "United States";

    [StringLength(8)]
    public string PayrollCurrency { get; set; } = "USD";

    [Required]
    public DateOnly JoiningDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(7));

    [Range(0, 10000000)]
    public decimal OfferedSalary { get; set; }

    [StringLength(500)]
    public string Notes { get; set; } = string.Empty;

    public bool SeedDefaultChecklist { get; set; } = true;
}

public class UpdateOnboardingRequest
{
    [Required, StringLength(60)]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(60)]
    public string LastName { get; set; } = string.Empty;

    [StringLength(120)]
    public string PersonalEmail { get; set; } = string.Empty;

    [StringLength(32)]
    public string Phone { get; set; } = string.Empty;

    public DateOnly? DateOfBirth { get; set; }

    [Required, StringLength(80)]
    public string JobTitle { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int DepartmentId { get; set; }

    public int? DesignationId { get; set; }

    public int? ManagerId { get; set; }

    public EmploymentType EmploymentType { get; set; } = EmploymentType.FullTime;

    [StringLength(80)]
    public string Location { get; set; } = "Headquarters";

    [StringLength(80)]
    public string Country { get; set; } = "United States";

    [StringLength(8)]
    public string PayrollCurrency { get; set; } = "USD";

    [Required]
    public DateOnly JoiningDate { get; set; }

    [Range(0, 10000000)]
    public decimal OfferedSalary { get; set; }

    [StringLength(500)]
    public string Notes { get; set; } = string.Empty;
}

public class CreateOnboardingTaskRequest
{
    [Required, StringLength(120)]
    public string Title { get; set; } = string.Empty;

    [StringLength(300)]
    public string Description { get; set; } = string.Empty;

    public OnboardingTaskCategory Category { get; set; } = OnboardingTaskCategory.HR;

    public int? AssignedToEmployeeId { get; set; }

    public DateOnly? DueDate { get; set; }

    public bool IsRequired { get; set; } = true;

    public int? LinkedDocumentId { get; set; }
}

public class UpdateOnboardingTaskStatusRequest
{
    [Required]
    public OnboardingTaskStatus Status { get; set; }

    public int? LinkedDocumentId { get; set; }
}

public class ReviewOnboardingRequest
{
    [Required]
    public ApprovalActionType Action { get; set; }

    [StringLength(300)]
    public string? Comment { get; set; }
}

public class OnboardingRecordViewModel : OnboardingRecord
{
    public string FullName => $"{FirstName} {LastName}".Trim();
    public string DepartmentName { get; set; } = string.Empty;
    public string? ManagerName { get; set; }
    public int TotalTasks { get; set; }
    public int CompletedTasks { get; set; }
}

public class OnboardingDetailViewModel
{
    public OnboardingRecordViewModel Record { get; set; } = new();
    public List<OnboardingTask> Tasks { get; set; } = [];
    public List<DocumentMetadata> Documents { get; set; } = [];
    public ApprovalInstance? ApprovalInstance { get; set; }
    public List<ApprovalActionRecord> ApprovalActions { get; set; } = [];
}

public class OnboardingDashboardSummary
{
    public int TotalRecords { get; set; }
    public int DraftCount { get; set; }
    public int PendingApprovalCount { get; set; }
    public int InProgressCount { get; set; }
    public int CompletedCount { get; set; }
    public int UpcomingJoinersNext30Days { get; set; }
    public int AverageCompletionPercent { get; set; }
}

