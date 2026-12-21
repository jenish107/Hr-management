using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

[BsonIgnoreExtraElements]
public class Designation
{
    [BsonId]
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(20)]
    public string Code { get; set; } = string.Empty;

    public int? DepartmentId { get; set; }

    [Range(1, 20)]
    public int Level { get; set; } = 1;

    [StringLength(240)]
    public string Description { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}

public class DesignationRequest
{
    [Required, StringLength(80)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(20)]
    public string Code { get; set; } = string.Empty;

    public int? DepartmentId { get; set; }

    [Range(1, 20)]
    public int Level { get; set; } = 1;

    [StringLength(240)]
    public string Description { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}

public class DesignationViewModel : Designation
{
    public string? DepartmentName { get; set; }
    public int EmployeeCount { get; set; }
}

