using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

public enum LeaveType
{
    Annual,
    Sick,
    Personal,
    Parental,
    Unpaid
}

public enum LeaveStatus
{
    Pending,
    Approved,
    Rejected
}

[BsonIgnoreExtraElements]
public class LeaveRequest
{
    [BsonId]
    public int Id { get; set; }

    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    public LeaveType LeaveType { get; set; } = LeaveType.Annual;

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    [Required, StringLength(300)]
    public string Reason { get; set; } = string.Empty;

    public LeaveStatus Status { get; set; } = LeaveStatus.Pending;

    public int? LeaveTypeId { get; set; }
    public bool IsHalfDay { get; set; }
    public string? HalfDaySession { get; set; }
    public decimal? CalculatedDays { get; set; }
    public string? SupportingDocumentUrl { get; set; }
    public int? ApprovalInstanceId { get; set; }
    public DateTime? CancelledAtUtc { get; set; }

    [StringLength(120)]
    public string? ReviewedBy { get; set; }

    [StringLength(240)]
    public string? ReviewerNote { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class CreateLeaveRequest
{
    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    public LeaveType LeaveType { get; set; } = LeaveType.Annual;

    public DateOnly StartDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(1));

    public DateOnly EndDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(2));

    [Required, StringLength(300)]
    public string Reason { get; set; } = string.Empty;
}

public class ReviewLeaveRequest
{
    public LeaveStatus Status { get; set; }

    [StringLength(120)]
    public string ReviewedBy { get; set; } = "HR Admin";

    [StringLength(240)]
    public string? ReviewerNote { get; set; }
}

public class LeaveRequestViewModel : LeaveRequest
{
    public string EmployeeName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public int TotalDays => Math.Max(1, EndDate.DayNumber - StartDate.DayNumber + 1);
}

