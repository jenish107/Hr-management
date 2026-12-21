using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

public enum EmployeeStatus
{
    Active,
    OnLeave,
    Probation,
    Resigned,
    Terminated,
    Inactive
}

public enum EmploymentType
{
    FullTime,
    PartTime,
    Contract,
    Intern
}

[BsonIgnoreExtraElements]
public class EmployeeAddress
{
    [StringLength(160)]
    public string Line1 { get; set; } = string.Empty;

    [StringLength(160)]
    public string Line2 { get; set; } = string.Empty;

    [StringLength(80)]
    public string City { get; set; } = string.Empty;

    [StringLength(80)]
    public string State { get; set; } = string.Empty;

    [StringLength(80)]
    public string Country { get; set; } = string.Empty;

    [StringLength(24)]
    public string PostalCode { get; set; } = string.Empty;
}

[BsonIgnoreExtraElements]
public class EmergencyContact
{
    [Required, StringLength(80)]
    public string Name { get; set; } = string.Empty;

    [StringLength(60)]
    public string Relationship { get; set; } = string.Empty;

    [Required, StringLength(32)]
    public string Phone { get; set; } = string.Empty;

    [StringLength(120)]
    public string Email { get; set; } = string.Empty;
}

[BsonIgnoreExtraElements]
public class Employee
{
    [BsonId]
    public int Id { get; set; }

    [Required, StringLength(24)]
    public string EmployeeCode { get; set; } = string.Empty;

    [Required, StringLength(60)]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(60)]
    public string LastName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [StringLength(120)]
    public string PersonalEmail { get; set; } = string.Empty;

    [StringLength(32)]
    public string Phone { get; set; } = string.Empty;

    public DateOnly? DateOfBirth { get; set; }

    [StringLength(32)]
    public string Gender { get; set; } = string.Empty;

    [StringLength(300)]
    public string ProfileImageUrl { get; set; } = string.Empty;

    public EmployeeAddress Address { get; set; } = new();

    public List<EmergencyContact> EmergencyContacts { get; set; } = [];

    [Required, StringLength(80)]
    public string JobTitle { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int DepartmentId { get; set; }

    public int? DesignationId { get; set; }

    [StringLength(80)]
    public string TeamName { get; set; } = string.Empty;

    [StringLength(80)]
    public string Branch { get; set; } = "Headquarters";

    public int? ManagerId { get; set; }

    public int? TeamLeaderId { get; set; }

    public EmploymentType EmploymentType { get; set; } = EmploymentType.FullTime;

    [StringLength(80)]
    public string Location { get; set; } = "Headquarters";

    [StringLength(80)]
    public string Country { get; set; } = "United States";

    [StringLength(8)]
    public string PayrollCurrency { get; set; } = "USD";

    public DateOnly HireDate { get; set; }

    public DateOnly? ProbationEndDate { get; set; }

    public DateOnly? ConfirmationDate { get; set; }

    public DateOnly? ResignationDate { get; set; }

    public DateOnly? TerminationDate { get; set; }

    [StringLength(300)]
    public string? ExitReason { get; set; }

    [Range(0, 10000000)]
    public decimal Salary { get; set; }

    public EmployeeStatus Status { get; set; } = EmployeeStatus.Active;
}

public class EmployeeRequest
{
    [Required, StringLength(60)]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(60)]
    public string LastName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [StringLength(120)]
    public string PersonalEmail { get; set; } = string.Empty;

    [StringLength(32)]
    public string Phone { get; set; } = string.Empty;

    public DateOnly? DateOfBirth { get; set; }

    [StringLength(32)]
    public string Gender { get; set; } = string.Empty;

    [StringLength(300)]
    public string ProfileImageUrl { get; set; } = string.Empty;

    public EmployeeAddress? Address { get; set; }

    public List<EmergencyContact>? EmergencyContacts { get; set; }

    [Required, StringLength(80)]
    public string JobTitle { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int DepartmentId { get; set; }

    public int? DesignationId { get; set; }

    [StringLength(80)]
    public string TeamName { get; set; } = string.Empty;

    [StringLength(80)]
    public string Branch { get; set; } = "Headquarters";

    public int? ManagerId { get; set; }

    public int? TeamLeaderId { get; set; }

    public EmploymentType EmploymentType { get; set; } = EmploymentType.FullTime;

    [StringLength(80)]
    public string Location { get; set; } = "Headquarters";

    [StringLength(80)]
    public string Country { get; set; } = "United States";

    [StringLength(8)]
    public string PayrollCurrency { get; set; } = "USD";

    public DateOnly HireDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    public DateOnly? ProbationEndDate { get; set; }

    public DateOnly? ConfirmationDate { get; set; }

    [Range(0, 10000000)]
    public decimal Salary { get; set; }

    public EmployeeStatus Status { get; set; } = EmployeeStatus.Active;
}

public class EmployeeViewModel : Employee
{
    public string FullName => $"{FirstName} {LastName}".Trim();
    public string DepartmentName { get; set; } = string.Empty;
    public string? DesignationTitle { get; set; }
    public string? ManagerName { get; set; }
    public string? TeamLeaderName { get; set; }
    public int DirectReportsCount { get; set; }
}

public class PagedEmployeesResult
{
    public List<EmployeeViewModel> Items { get; set; } = [];
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
}
