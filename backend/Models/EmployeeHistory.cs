using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

public enum LifecycleAction
{
    Confirm,
    Resign,
    Terminate,
    Activate,
    Deactivate
}

[BsonIgnoreExtraElements]
public class EmployeeHistoryEntry
{
    [BsonId]
    public int Id { get; set; }

    public int EmployeeId { get; set; }

    public string EventType { get; set; } = string.Empty;

    public string Summary { get; set; } = string.Empty;

    public string? BeforeJson { get; set; }

    public string? AfterJson { get; set; }

    public int? ActorUserId { get; set; }

    public string ActorEmail { get; set; } = "system";

    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}

public class EmployeeLifecycleRequest
{
    [Required]
    public LifecycleAction Action { get; set; }

    public DateOnly? EffectiveDate { get; set; }

    [StringLength(300)]
    public string? Reason { get; set; }
}

