using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

public enum HelpdeskCategory
{
    Payroll,
    Attendance,
    Leave,
    Documents,
    Benefits,
    ITSupport,
    GeneralHR
}

public enum HelpdeskPriority
{
    Low,
    Medium,
    High,
    Urgent
}

public enum HelpdeskStatus
{
    Open,
    Assigned,
    InProgress,
    WaitingForEmployee,
    Resolved,
    Closed,
    Reopened
}

[BsonIgnoreExtraElements]
public class HelpdeskTicket
{
    [BsonId]
    public int Id { get; set; }

    [StringLength(32)]
    public string TicketNumber { get; set; } = string.Empty;

    public int? EmployeeId { get; set; }

    public int CreatedByUserId { get; set; }

    [Required, StringLength(140)]
    public string Subject { get; set; } = string.Empty;

    [Required, StringLength(2000)]
    public string Description { get; set; } = string.Empty;

    public HelpdeskCategory Category { get; set; } = HelpdeskCategory.GeneralHR;

    public HelpdeskPriority Priority { get; set; } = HelpdeskPriority.Medium;

    public HelpdeskStatus Status { get; set; } = HelpdeskStatus.Open;

    public int? AssignedToEmployeeId { get; set; }

    [StringLength(120)]
    public string? AssignedToName { get; set; }

    public List<int> AttachmentDocumentIds { get; set; } = [];

    [StringLength(1000)]
    public string? ResolutionSummary { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? ResolvedAtUtc { get; set; }

    public DateTime? ClosedAtUtc { get; set; }
}

[BsonIgnoreExtraElements]
public class HelpdeskMessage
{
    [BsonId]
    public int Id { get; set; }

    public int TicketId { get; set; }

    public int SenderUserId { get; set; }

    [StringLength(120)]
    public string SenderName { get; set; } = string.Empty;

    [StringLength(40)]
    public string SenderRole { get; set; } = string.Empty;

    [Required, StringLength(2000)]
    public string Message { get; set; } = string.Empty;

    public List<int> AttachmentDocumentIds { get; set; } = [];

    public bool IsInternalNote { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class CreateHelpdeskTicketRequest
{
    [Required, StringLength(140)]
    public string Subject { get; set; } = string.Empty;

    [Required, StringLength(2000)]
    public string Description { get; set; } = string.Empty;

    public HelpdeskCategory Category { get; set; } = HelpdeskCategory.GeneralHR;

    public HelpdeskPriority Priority { get; set; } = HelpdeskPriority.Medium;
}

public class UpdateHelpdeskTicketRequest
{
    [Required, StringLength(140)]
    public string Subject { get; set; } = string.Empty;

    [Required, StringLength(2000)]
    public string Description { get; set; } = string.Empty;

    public HelpdeskCategory Category { get; set; } = HelpdeskCategory.GeneralHR;

    public HelpdeskPriority Priority { get; set; } = HelpdeskPriority.Medium;
}

public class AssignHelpdeskTicketRequest
{
    [Range(1, int.MaxValue)]
    public int AssignedToEmployeeId { get; set; }
}

public class AddHelpdeskMessageRequest
{
    [Required, StringLength(2000)]
    public string Message { get; set; } = string.Empty;

    public List<int>? AttachmentDocumentIds { get; set; }
}

public class UpdateHelpdeskStatusRequest
{
    [Required]
    public HelpdeskStatus Status { get; set; }

    [StringLength(1000)]
    public string? ResolutionSummary { get; set; }
}

public class LinkHelpdeskAttachmentRequest
{
    [Range(1, int.MaxValue)]
    public int DocumentId { get; set; }
}

public class HelpdeskTicketViewModel : HelpdeskTicket
{
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeEmail { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public int MessageCount { get; set; }
}

public class HelpdeskDetailViewModel
{
    public HelpdeskTicketViewModel Ticket { get; set; } = new();
    public List<HelpdeskMessage> Messages { get; set; } = [];
    public List<DocumentMetadata> Attachments { get; set; } = [];
}

public class HelpdeskDashboardSummary
{
    public int TotalTickets { get; set; }
    public int OpenCount { get; set; }
    public int InProgressCount { get; set; }
    public int WaitingForEmployeeCount { get; set; }
    public int ResolvedOrClosedCount { get; set; }
    public int UrgentOrHighCount { get; set; }
}

