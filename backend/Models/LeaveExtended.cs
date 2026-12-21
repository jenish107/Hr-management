using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

[BsonIgnoreExtraElements]
public class LeaveTypeDefinition
{
    [BsonId]
    public int Id { get; set; }

    [Required, StringLength(60)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(20)]
    public string Code { get; set; } = string.Empty;

    [Range(0, 365)]
    public decimal AnnualQuotaDays { get; set; } = 12;

    public bool IsPaid { get; set; } = true;
    public bool AllowHalfDay { get; set; } = true;
    public bool RequiresDocument { get; set; }
    public int? MaxConsecutiveDays { get; set; }
    public bool IsActive { get; set; } = true;
}

[BsonIgnoreExtraElements]
public class LeaveBalance
{
    [BsonId]
    public int Id { get; set; }

    public int EmployeeId { get; set; }
    public int LeaveTypeId { get; set; }
    public string LeaveTypeCode { get; set; } = string.Empty;
    public string LeaveTypeName { get; set; } = string.Empty;
    public int Year { get; set; }
    public decimal AllocatedDays { get; set; }
    public decimal UsedDays { get; set; }
    public decimal PendingDays { get; set; }
    public decimal AvailableDays => Math.Max(0, AllocatedDays - UsedDays - PendingDays);
}

[BsonIgnoreExtraElements]
public class HolidayRecord
{
    [BsonId]
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    public DateOnly Date { get; set; }

    [StringLength(80)]
    public string Country { get; set; } = "United States";

    public bool IsOptional { get; set; }

    [StringLength(200)]
    public string Description { get; set; } = string.Empty;
}

public class ApplyLeaveExtendedRequest
{
    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    public int? LeaveTypeId { get; set; }
    public LeaveType LeaveType { get; set; } = LeaveType.Annual;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsHalfDay { get; set; }
    public string? HalfDaySession { get; set; }

    [Required, StringLength(300)]
    public string Reason { get; set; } = string.Empty;

    [StringLength(300)]
    public string? SupportingDocumentUrl { get; set; }
}

