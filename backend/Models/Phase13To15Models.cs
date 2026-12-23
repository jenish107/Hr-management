using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

// === Phase 13: Notifications & Announcements ===
[BsonIgnoreExtraElements]
public class NotificationRecord
{
    [BsonId]
    public int Id { get; set; }
    public int RecipientUserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Type { get; set; } = "Info";
    public string Category { get; set; } = "System";
    public string Module { get; set; } = "System";
    public int? ReferenceId { get; set; }
    public string? LinkUrl { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

[BsonIgnoreExtraElements]
public class AnnouncementRecord
{
    [BsonId]
    public int Id { get; set; }
    [Required, StringLength(120)]
    public string Title { get; set; } = string.Empty;
    [Required, StringLength(1000)]
    public string Content { get; set; } = string.Empty;
    public string Audience { get; set; } = "All";
    public int CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

// === Phase 14: Document Management ===
[BsonIgnoreExtraElements]
public class DocumentMetadata
{
    [BsonId]
    public int Id { get; set; }
    public int? EmployeeId { get; set; }
    [Required, StringLength(120)]
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = "Policy";
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public long SizeBytes { get; set; }
    public string Sha256Checksum { get; set; } = string.Empty;
    public DateOnly? ExpiryDate { get; set; }
    public bool IsVerified { get; set; }
    public int UploadedByUserId { get; set; }
    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;
}

// === Phase 15: HR Analytics ===
public class HrAnalyticsOverview
{
    public int TotalEmployees { get; set; }
    public int ActiveEmployees { get; set; }
    public int OnLeaveEmployees { get; set; }
    public int ProbationEmployees { get; set; }
    public int TotalDepartments { get; set; }
    public int TodayPresentCount { get; set; }
    public int PendingLeavesCount { get; set; }
    public int ApprovedLeavesCount { get; set; }
    public decimal? TotalAnnualPayroll { get; set; }
    public int OpenJobsCount { get; set; }
    public int TotalCandidatesCount { get; set; }
    public int TrainingProgramsCount { get; set; }
    public int CompletedTrainingsCount { get; set; }
    public int TotalAssetsCount { get; set; }
    public int AssignedAssetsCount { get; set; }
    public int PendingExpensesCount { get; set; }
    public decimal ApprovedExpensesTotal { get; set; }
    public List<DepartmentHeadcountItem> DepartmentDistribution { get; set; } = [];
    public Dictionary<string, int> RecruitmentPipeline { get; set; } = [];
}

