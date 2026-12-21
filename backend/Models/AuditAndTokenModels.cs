using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

[BsonIgnoreExtraElements]
public class AuditLog
{
    [BsonId]
    public int Id { get; set; }

    public int? ActorUserId { get; set; }

    public string ActorEmail { get; set; } = "system";

    public string ActorRole { get; set; } = "system";

    public string Action { get; set; } = string.Empty;

    public string Module { get; set; } = string.Empty;

    public string EntityType { get; set; } = string.Empty;

    public string? EntityId { get; set; }

    public string? BeforeJson { get; set; }

    public string? AfterJson { get; set; }

    public string? IpAddress { get; set; }

    public string? UserAgent { get; set; }

    public string? Notes { get; set; }

    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}

public class PagedAuditLogsResult
{
    public List<AuditLog> Items { get; set; } = [];
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
}

[BsonIgnoreExtraElements]
public class RefreshTokenRecord
{
    [BsonId]
    public int Id { get; set; }

    public int UserId { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public string FamilyId { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? RevokedAtUtc { get; set; }

    public string? ReplacedByTokenHash { get; set; }

    public string? CreatedByIp { get; set; }

    public string? UserAgent { get; set; }
}

