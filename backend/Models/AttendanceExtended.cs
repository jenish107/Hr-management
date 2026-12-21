using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

public enum CorrectionStatus
{
    Pending,
    Approved,
    Rejected
}

[BsonIgnoreExtraElements]
public class OfficeLocation
{
    [BsonId]
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [StringLength(240)]
    public string Address { get; set; } = string.Empty;

    [Range(-90, 90)]
    public double Latitude { get; set; }

    [Range(-180, 180)]
    public double Longitude { get; set; }

    [Range(10, 10000)]
    public int GeofenceRadiusMeters { get; set; } = 150;

    [Range(5, 1000)]
    public int MaxAccuracyMeters { get; set; } = 100;

    public bool AllowWebAttendance { get; set; } = true;
    public bool AllowGpsAttendance { get; set; } = true;
    public bool AllowRemoteAttendance { get; set; } = true;
    public bool IsActive { get; set; } = true;
}

[BsonIgnoreExtraElements]
public class ShiftDefinition
{
    [BsonId]
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(20)]
    public string Code { get; set; } = string.Empty;

    [Required, StringLength(5)]
    public string StartTime { get; set; } = "09:00";

    [Required, StringLength(5)]
    public string EndTime { get; set; } = "17:30";

    public bool IsOvernight { get; set; }
    public bool IsFlexible { get; set; }

    [Range(0, 180)]
    public int GracePeriodMinutes { get; set; } = 15;

    [Range(1, 12)]
    public decimal HalfDayHoursThreshold { get; set; } = 4.0m;

    [Range(1, 16)]
    public decimal FullDayHours { get; set; } = 8.0m;

    public int? DepartmentId { get; set; }
    public string TeamName { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
}

[BsonIgnoreExtraElements]
public class AttendanceCorrectionRequest
{
    [BsonId]
    public int Id { get; set; }

    public int EmployeeId { get; set; }
    public int? AttendanceRecordId { get; set; }
    public DateOnly Date { get; set; }
    public string? RequestedCheckInTime { get; set; }
    public string? RequestedCheckOutTime { get; set; }
    public AttendanceStatus RequestedStatus { get; set; } = AttendanceStatus.Present;

    [Required, StringLength(300)]
    public string Reason { get; set; } = string.Empty;

    [StringLength(300)]
    public string? SupportingDocumentUrl { get; set; }

    public CorrectionStatus Status { get; set; } = CorrectionStatus.Pending;
    public int? ReviewedByUserId { get; set; }
    public string? ReviewedByName { get; set; }
    public string? ReviewerComment { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class AttendanceCorrectionViewModel : AttendanceCorrectionRequest
{
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
}

public class CheckInOutRequest
{
    public AttendanceMethod Method { get; set; } = AttendanceMethod.Web;
    public int? OfficeLocationId { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? AccuracyMeters { get; set; }
    public bool PermissionDenied { get; set; }
    [StringLength(200)]
    public string Notes { get; set; } = string.Empty;
}

public class BreakActionRequest
{
    [StringLength(60)]
    public string Label { get; set; } = "Break";
}

public class CreateCorrectionRequest
{
    public DateOnly Date { get; set; }
    public string? RequestedCheckInTime { get; set; }
    public string? RequestedCheckOutTime { get; set; }
    public AttendanceStatus RequestedStatus { get; set; } = AttendanceStatus.Present;
    [Required, StringLength(300)]
    public string Reason { get; set; } = string.Empty;
    [StringLength(300)]
    public string? SupportingDocumentUrl { get; set; }
}

public class ReviewCorrectionRequest
{
    public CorrectionStatus Status { get; set; }
    [StringLength(240)]
    public string? ReviewerComment { get; set; }
}

