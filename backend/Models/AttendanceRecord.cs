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

