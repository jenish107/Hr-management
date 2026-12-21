using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

[BsonIgnoreExtraElements]
public class AttendancePolicySettings
{
    public bool AllowWebAttendance { get; set; } = true;
    public bool AllowGpsAttendance { get; set; } = true;
    public bool RequireGpsForOfficeStaff { get; set; } = false;
    [Range(10, 5000)]
    public int DefaultGeofenceRadiusMeters { get; set; } = 150;
    public string WorkStartTime { get; set; } = "09:00";
    public string WorkEndTime { get; set; } = "17:30";
    [Range(0, 120)]
    public int GracePeriodMinutes { get; set; } = 15;
    [Range(1, 12)]
    public decimal HalfDayHoursThreshold { get; set; } = 4.0m;
}

[BsonIgnoreExtraElements]
public class PayrollPreferenceSettings
{
    public string DefaultPayFrequency { get; set; } = "Monthly";
    [Range(1, 28)]
    public int PayDayOfMonth { get; set; } = 28;
    [Range(1, 4)]
    public decimal OvertimeMultiplier { get; set; } = 1.5m;
    [Range(1, 12)]
    public int TaxYearStartMonth { get; set; } = 1;
}

[BsonIgnoreExtraElements]
public class CompanySettings
{
    [BsonId]
    public int Id { get; set; } = 1;

    [Required, StringLength(120)]
    public string CompanyName { get; set; } = "PeoplePulse HR";

    [StringLength(160)]
    public string LegalName { get; set; } = string.Empty;

    [StringLength(300)]
    public string LogoUrl { get; set; } = string.Empty;

    [EmailAddress, StringLength(120)]
    public string ContactEmail { get; set; } = string.Empty;

    [StringLength(40)]
    public string ContactPhone { get; set; } = string.Empty;

    [StringLength(200)]
    public string Website { get; set; } = string.Empty;

    [StringLength(160)]
    public string AddressLine1 { get; set; } = string.Empty;

    [StringLength(160)]
    public string AddressLine2 { get; set; } = string.Empty;

    [StringLength(80)]
    public string City { get; set; } = string.Empty;

    [StringLength(80)]
    public string State { get; set; } = string.Empty;

    [StringLength(80)]
    public string Country { get; set; } = "United States";

    [StringLength(24)]
    public string PostalCode { get; set; } = string.Empty;

    [Required, StringLength(64)]
    public string DefaultTimezone { get; set; } = "UTC";

    [Required, StringLength(8)]
    public string DefaultCurrency { get; set; } = "USD";

    public List<string> WorkingDays { get; set; } =
    [
        "Monday", "Tuesday", "Wednesday", "Thursday", "Friday"
    ];

    public AttendancePolicySettings Attendance { get; set; } = new();

    public PayrollPreferenceSettings Payroll { get; set; } = new();

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public int? UpdatedByUserId { get; set; }
}

public class CompanyProfilePublicViewModel
{
    public string CompanyName { get; set; } = "PeoplePulse HR";
    public string LogoUrl { get; set; } = string.Empty;
    public string DefaultTimezone { get; set; } = "UTC";
    public string DefaultCurrency { get; set; } = "USD";
    public List<string> WorkingDays { get; set; } = [];
    public AttendancePolicySettings Attendance { get; set; } = new();
}

