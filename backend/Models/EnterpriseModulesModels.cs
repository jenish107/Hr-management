using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

// === Phase 8: Performance Management ===
[BsonIgnoreExtraElements]
public class EmployeeGoal
{
    [BsonId]
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    [Required, StringLength(120)]
    public string Title { get; set; } = string.Empty;
    [StringLength(300)]
    public string Description { get; set; } = string.Empty;
    public string Period { get; set; } = "Q1 2026";
    [Range(0, 100)]
    public int ProgressPercent { get; set; }
    public string Status { get; set; } = "InProgress";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

[BsonIgnoreExtraElements]
public class PerformanceReview
{
    [BsonId]
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string Cycle { get; set; } = "Q1 2026";
    public string SelfAssessment { get; set; } = string.Empty;
    public string ManagerFeedback { get; set; } = string.Empty;
    public string TeamLeaderFeedback { get; set; } = string.Empty;
    [Range(1, 5)]
    public decimal Rating { get; set; } = 3.0m;
    public string Status { get; set; } = "Draft";
    public int? ReviewedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

// === Phase 9: Recruitment Management ===
public enum CandidateStage
{
    Applied,
    Screening,
    Shortlisted,
    Interview,
    Selected,
    Offer,
    Hired,
    Rejected
}

[BsonIgnoreExtraElements]
public class JobOpening
{
    [BsonId]
    public int Id { get; set; }
    [Required, StringLength(120)]
    public string Title { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public int? DepartmentId { get; set; }
    public string Location { get; set; } = "Remote";
    public string EmploymentType { get; set; } = "FullTime";
    public int OpenPositions { get; set; } = 1;
    public string Description { get; set; } = string.Empty;
    public string Status { get; set; } = "Open";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

[BsonIgnoreExtraElements]
public class CandidateRecord
{
    [BsonId]
    public int Id { get; set; }
    public int JobOpeningId { get; set; }
    [Required, StringLength(100)]
    public string FullName { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string ResumeUrl { get; set; } = string.Empty;
    public CandidateStage Stage { get; set; } = CandidateStage.Applied;
    public string Notes { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

[BsonIgnoreExtraElements]
public class InterviewSchedule
{
    [BsonId]
    public int Id { get; set; }
    public int CandidateId { get; set; }
    public string InterviewerName { get; set; } = string.Empty;
    public DateTime ScheduledAtUtc { get; set; }
    public string Mode { get; set; } = "Video";
    public string Feedback { get; set; } = string.Empty;
    public string Status { get; set; } = "Scheduled";
}

// === Phase 10: Training & Development ===
[BsonIgnoreExtraElements]
public class TrainingProgram
{
    [BsonId]
    public int Id { get; set; }
    [Required, StringLength(120)]
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = "Technical";
    public string TrainerName { get; set; } = string.Empty;
    public int DurationHours { get; set; } = 8;
    public DateOnly StartDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public string Status { get; set; } = "Active";
    public string Description { get; set; } = string.Empty;
}

[BsonIgnoreExtraElements]
public class TrainingEnrollment
{
    [BsonId]
    public int Id { get; set; }
    public int ProgramId { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string Status { get; set; } = "Enrolled";
    public int CompletionPercent { get; set; }
    public string Feedback { get; set; } = string.Empty;
    public string? CertificateUrl { get; set; }
    public DateTime EnrolledAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
}

// === Phase 11: Asset Management ===
public enum AssetStatus
{
    Available,
    Assigned,
    UnderMaintenance,
    Damaged,
    Retired
}

[BsonIgnoreExtraElements]
public class CompanyAsset
{
    [BsonId]
    public int Id { get; set; }
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "Laptop";
    [Required, StringLength(60)]
    public string SerialNumber { get; set; } = string.Empty;
    public DateOnly PurchaseDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public decimal PurchasePrice { get; set; }
    public DateOnly? WarrantyUntil { get; set; }
    public AssetStatus Status { get; set; } = AssetStatus.Available;
    public int? AssignedToEmployeeId { get; set; }
    public string? AssignedToName { get; set; }
}

[BsonIgnoreExtraElements]
public class AssetAssignment
{
    [BsonId]
    public int Id { get; set; }
    public int AssetId { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ReturnedAtUtc { get; set; }
    public string Notes { get; set; } = string.Empty;
}

// === Phase 12: Expense Management ===
public enum ExpenseStatus
{
    Pending,
    Approved,
    Rejected,
    Reimbursed
}

[BsonIgnoreExtraElements]
public class ExpenseClaim
{
    [BsonId]
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string Category { get; set; } = "Travel";
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    [Required, StringLength(300)]
    public string Description { get; set; } = string.Empty;
    public string? ReceiptUrl { get; set; }
    public ExpenseStatus Status { get; set; } = ExpenseStatus.Pending;
    public int? ApprovalInstanceId { get; set; }
    public int? ReviewedByUserId { get; set; }
    public string? ReviewerComment { get; set; }
    public DateTime? ReimbursedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

