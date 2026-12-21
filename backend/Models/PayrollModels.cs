using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

public enum PayrollRunStatus
{
    Draft,
    PendingApproval,
    Approved,
    Paid,
    Rejected
}

[BsonIgnoreExtraElements]
public class TaxBracket
{
    public decimal MinAmount { get; set; }
    public decimal? MaxAmount { get; set; }
    public decimal RatePercent { get; set; }
}

[BsonIgnoreExtraElements]
public class PayrollComponentItem
{
    [Required, StringLength(80)]
    public string Name { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public bool IsPercentageOfBase { get; set; }
    public bool IsTaxable { get; set; } = true;
}

[BsonIgnoreExtraElements]
public class PayrollRuleConfig
{
    [BsonId]
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string Country { get; set; } = "United States";

    [Required, StringLength(8)]
    public string Currency { get; set; } = "USD";

    public DateOnly EffectiveDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    [StringLength(20)]
    public string PayFrequency { get; set; } = "Monthly";

    public List<TaxBracket> TaxBrackets { get; set; } = [];

    public decimal EmployeeContributionPercent { get; set; }
    public decimal EmployerContributionPercent { get; set; }
    public decimal OvertimeMultiplier { get; set; } = 1.5m;
    public int StandardWorkingDaysPerMonth { get; set; } = 22;
    public int StandardHoursPerDay { get; set; } = 8;
    public bool IsActive { get; set; } = true;
}

[BsonIgnoreExtraElements]
public class ExchangeRateRecord
{
    [BsonId]
    public int Id { get; set; }

    [Required, StringLength(8)]
    public string FromCurrency { get; set; } = "USD";

    [Required, StringLength(8)]
    public string ToCurrency { get; set; } = "USD";

    public decimal Rate { get; set; } = 1.0m;

    public DateOnly EffectiveDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    [Required, StringLength(80)]
    public string Source { get; set; } = "Manual";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

[BsonIgnoreExtraElements]
public class SalaryStructure
{
    [BsonId]
    public int Id { get; set; }

    public int EmployeeId { get; set; }

    [Required, StringLength(8)]
    public string Currency { get; set; } = "USD";

    [StringLength(20)]
    public string PayFrequency { get; set; } = "Monthly";

    public decimal BaseSalaryMonthly { get; set; }
    public List<PayrollComponentItem> Allowances { get; set; } = [];
    public List<PayrollComponentItem> Deductions { get; set; } = [];
    public DateOnly EffectiveDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public bool IsActive { get; set; } = true;
}

[BsonIgnoreExtraElements]
public class PayrollRun
{
    [BsonId]
    public int Id { get; set; }

    public string PeriodCode { get; set; } = string.Empty;
    public int Year { get; set; }
    public int Month { get; set; }
    public string PayFrequency { get; set; } = "Monthly";
    public string BaseCurrency { get; set; } = "USD";
    public PayrollRunStatus Status { get; set; } = PayrollRunStatus.Draft;
    public decimal TotalGrossBaseCurrency { get; set; }
    public decimal TotalNetBaseCurrency { get; set; }
    public decimal TotalTaxBaseCurrency { get; set; }
    public int ItemCount { get; set; }
    public int? ApprovalInstanceId { get; set; }
    public int CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? FinalizedAtUtc { get; set; }
}

[BsonIgnoreExtraElements]
public class PayrollItem
{
    [BsonId]
    public int Id { get; set; }

    public int PayrollRunId { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string Country { get; set; } = "United States";
    public string Currency { get; set; } = "USD";
    public decimal ExchangeRateUsed { get; set; } = 1.0m;
    public DateOnly ExchangeRateDate { get; set; }
    public string ExchangeRateSource { get; set; } = "Identity";
    public decimal BaseSalary { get; set; }
    public decimal AllowancesTotal { get; set; }
    public decimal Bonuses { get; set; }
    public int OvertimeMinutes { get; set; }
    public decimal OvertimePay { get; set; }
    public decimal UnpaidLeaveDays { get; set; }
    public decimal UnpaidLeaveDeduction { get; set; }
    public decimal GrossSalary { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal StatutoryContribution { get; set; }
    public decimal EmployerContribution { get; set; }
    public decimal DeductionsTotal { get; set; }
    public decimal NetSalary { get; set; }
    public decimal NetSalaryInBaseCurrency { get; set; }
    public int? RuleIdSnapshot { get; set; }
    public DateOnly? RuleEffectiveDateSnapshot { get; set; }
    public bool IsFinalized { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class GeneratePayrollRunRequest
{
    [Range(2020, 2100)]
    public int Year { get; set; } = DateTime.UtcNow.Year;
    [Range(1, 12)]
    public int Month { get; set; } = DateTime.UtcNow.Month;
    [StringLength(20)]
    public string PayFrequency { get; set; } = "Monthly";
    public bool SubmitForApproval { get; set; }
}

public class ReviewPayrollRunRequest
{
    public PayrollRunStatus Status { get; set; }
    [StringLength(240)]
    public string? Comment { get; set; }
}

