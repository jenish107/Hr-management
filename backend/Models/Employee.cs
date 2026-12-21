using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

public enum EmployeeStatus
{
    Active,
    OnLeave,
    Probation,
    Inactive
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

    [StringLength(32)]
    public string Phone { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string JobTitle { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int DepartmentId { get; set; }

    [StringLength(80)]
    public string Location { get; set; } = "Headquarters";

    public DateOnly HireDate { get; set; }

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

    [StringLength(32)]
    public string Phone { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string JobTitle { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int DepartmentId { get; set; }

    [StringLength(80)]
    public string Location { get; set; } = "Headquarters";

    public DateOnly HireDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Range(0, 10000000)]
    public decimal Salary { get; set; }

    public EmployeeStatus Status { get; set; } = EmployeeStatus.Active;
}

public class EmployeeViewModel : Employee
{
    public string FullName => $"{FirstName} {LastName}".Trim();
    public string DepartmentName { get; set; } = string.Empty;
}

public class PagedEmployeesResult
{
    public List<EmployeeViewModel> Items { get; set; } = [];
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
}

