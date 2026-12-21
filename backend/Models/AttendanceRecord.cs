using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

public enum AttendanceStatus
{
    Present,
    Remote,
    Late,
    HalfDay,
    Absent
}

public enum AttendanceMethod
{
    Web,
    GPS,
    Remote,
    Manual
}

public enum GpsVerificationStatus
{
    NotRequired,
    Verified,
    OutsideGeofence,
    InaccurateLocation,
    PermissionDenied
}

[BsonIgnoreExtraElements]
public class AttendanceBreak
{
    public string Label { get; set; } = "Break";
    public DateTime StartUtc { get; set; }
    public DateTime? EndUtc { get; set; }
    public int DurationMinutes { get; set; }
}

[BsonIgnoreExtraElements]
public class AttendanceLocationSnapshot
{
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? AccuracyMeters { get; set; }
    public double? DistanceMeters { get; set; }
    public int? OfficeLocationId { get; set; }
    public string? OfficeName { get; set; }
    public GpsVerificationStatus VerificationStatus { get; set; } = GpsVerificationStatus.NotRequired;
    public DateTime? VerifiedAtUtc { get; set; }
    public string? FailureReason { get; set; }
}

[BsonIgnoreExtraElements]
public class AttendanceRecord
{
    [BsonId]
    public int Id { get; set; }

    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    public DateOnly Date { get; set; }

    public string? CheckInTime { get; set; }

    public string? CheckOutTime { get; set; }

    public DateTime? CheckInUtc { get; set; }

    public DateTime? CheckOutUtc { get; set; }

    public string Timezone { get; set; } = "UTC";

    public AttendanceMethod Method { get; set; } = AttendanceMethod.Web;

    public int? ShiftId { get; set; }

    public string? ShiftName { get; set; }

    public List<AttendanceBreak> Breaks { get; set; } = [];

    public int TotalBreakMinutes { get; set; }

    public int WorkedMinutes { get; set; }

    public int OvertimeMinutes { get; set; }

    public bool IsLate { get; set; }

    public int LateByMinutes { get; set; }

    public int EarlyDepartureMinutes { get; set; }

    public AttendanceLocationSnapshot? CheckInLocation { get; set; }

    public AttendanceLocationSnapshot? CheckOutLocation { get; set; }

    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;

    [StringLength(200)]
    public string Notes { get; set; } = string.Empty;
}

public class AttendanceRequest
{
    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    public string? CheckInTime { get; set; }

    public string? CheckOutTime { get; set; }

    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;

    [StringLength(200)]
    public string Notes { get; set; } = string.Empty;
}

public class AttendanceViewModel : AttendanceRecord
{
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
}
