using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

[BsonIgnoreExtraElements]
public class Department
{
    [BsonId]
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(16)]
    public string Code { get; set; } = string.Empty;

    [StringLength(240)]
    public string Description { get; set; } = string.Empty;

    [StringLength(80)]
    public string ManagerName { get; set; } = string.Empty;

    [Range(0, 100000000)]
    public decimal AnnualBudget { get; set; }
}

public class DepartmentRequest
{
    [Required, StringLength(80)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(16)]
    public string Code { get; set; } = string.Empty;

    [StringLength(240)]
    public string Description { get; set; } = string.Empty;

    [StringLength(80)]
    public string ManagerName { get; set; } = string.Empty;

    [Range(0, 100000000)]
    public decimal AnnualBudget { get; set; }
}

public class DepartmentViewModel : Department
{
    public int EmployeeCount { get; set; }
}

