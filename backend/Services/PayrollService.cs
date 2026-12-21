using System.Net;
using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace HrManagement.Backend.Services;

public sealed class PayrollService
{
    private readonly HrDataStore _store;
    private readonly ApprovalWorkflowService _workflowService;
    private readonly IMongoCollection<PayrollRuleConfig> _rules;
    private readonly IMongoCollection<ExchangeRateRecord> _rates;
    private readonly IMongoCollection<SalaryStructure> _structures;
    private readonly IMongoCollection<PayrollRun> _runs;
    private readonly IMongoCollection<PayrollItem> _items;
    private readonly IMongoCollection<Employee> _employees;
    private readonly IMongoCollection<AttendanceRecord> _attendance;
    private readonly IMongoCollection<LeaveRequest> _leaves;

    public PayrollService(
        IOptions<MongoDbSettings> options,
        HrDataStore store,
        ApprovalWorkflowService workflowService)
    {
        _store = store;
        _workflowService = workflowService;
        var client = new MongoClient(options.Value.ConnectionString);
        var db = client.GetDatabase(options.Value.DatabaseName);

        _rules = db.GetCollection<PayrollRuleConfig>("payroll_rules");
        _rates = db.GetCollection<ExchangeRateRecord>("exchange_rates");
        _structures = db.GetCollection<SalaryStructure>("salary_structures");
        _runs = db.GetCollection<PayrollRun>("payroll_runs");
        _items = db.GetCollection<PayrollItem>("payroll_items");
        _employees = db.GetCollection<Employee>("employees");
        _attendance = db.GetCollection<AttendanceRecord>("attendance_records");
        _leaves = db.GetCollection<LeaveRequest>("leave_requests");

        SeedDefaults();
        EnsureIndexes();
    }

    private void SeedDefaults()
    {
        if (_rules.CountDocuments(FilterDefinition<PayrollRuleConfig>.Empty) == 0)
        {
            _rules.InsertMany([
                new PayrollRuleConfig
                {
                    Id = _store.AllocateNextId("payroll_rules"),
                    Country = "United States",
                    Currency = "USD",
                    EffectiveDate = new DateOnly(2026, 1, 1),
                    PayFrequency = "Monthly",
                    TaxBrackets =
                    [
                        new TaxBracket { MinAmount = 0, MaxAmount = 3000, RatePercent = 10 },
                        new TaxBracket { MinAmount = 3000, MaxAmount = 8000, RatePercent = 18 },
                        new TaxBracket { MinAmount = 8000, MaxAmount = null, RatePercent = 24 }
                    ],
                    EmployeeContributionPercent = 7.65m,
                    EmployerContributionPercent = 7.65m,
                    OvertimeMultiplier = 1.5m,
                    StandardWorkingDaysPerMonth = 22,
                    StandardHoursPerDay = 8,
                    IsActive = true
                },
                new PayrollRuleConfig
                {
                    Id = _store.AllocateNextId("payroll_rules"),
                    Country = "India",
                    Currency = "INR",
                    EffectiveDate = new DateOnly(2026, 1, 1),
                    PayFrequency = "Monthly",
                    TaxBrackets =
                    [
                        new TaxBracket { MinAmount = 0, MaxAmount = 60000, RatePercent = 0 },
                        new TaxBracket { MinAmount = 60000, MaxAmount = 120000, RatePercent = 10 },
                        new TaxBracket { MinAmount = 120000, MaxAmount = null, RatePercent = 20 }
                    ],
                    EmployeeContributionPercent = 12.0m,
                    EmployerContributionPercent = 12.0m,
                    OvertimeMultiplier = 2.0m,
                    StandardWorkingDaysPerMonth = 22,
                    StandardHoursPerDay = 8,
                    IsActive = true
                },
                new PayrollRuleConfig
                {
                    Id = _store.AllocateNextId("payroll_rules"),
                    Country = "United Kingdom",
                    Currency = "GBP",
                    EffectiveDate = new DateOnly(2026, 1, 1),
                    PayFrequency = "Monthly",
                    TaxBrackets =
                    [
                        new TaxBracket { MinAmount = 0, MaxAmount = 1048, RatePercent = 0 },
                        new TaxBracket { MinAmount = 1048, MaxAmount = 4189, RatePercent = 20 },
                        new TaxBracket { MinAmount = 4189, MaxAmount = null, RatePercent = 40 }
                    ],
                    EmployeeContributionPercent = 8.0m,
                    EmployerContributionPercent = 13.8m,
                    OvertimeMultiplier = 1.5m,
                    StandardWorkingDaysPerMonth = 22,
                    StandardHoursPerDay = 8,
                    IsActive = true
                }
            ]);
        }

        if (_rates.CountDocuments(FilterDefinition<ExchangeRateRecord>.Empty) == 0)
        {
            var eff = new DateOnly(2026, 1, 1);
            _rates.InsertMany([
                new ExchangeRateRecord { Id = _store.AllocateNextId("exchange_rates"), FromCurrency = "INR", ToCurrency = "USD", Rate = 0.012m, EffectiveDate = eff, Source = "DefaultSeed" },
                new ExchangeRateRecord { Id = _store.AllocateNextId("exchange_rates"), FromCurrency = "GBP", ToCurrency = "USD", Rate = 1.27m, EffectiveDate = eff, Source = "DefaultSeed" },
                new ExchangeRateRecord { Id = _store.AllocateNextId("exchange_rates"), FromCurrency = "EUR", ToCurrency = "USD", Rate = 1.09m, EffectiveDate = eff, Source = "DefaultSeed" }
            ]);
        }
    }

    private void EnsureIndexes()
    {
        try
        {
            _runs.Indexes.CreateOne(new CreateIndexModel<PayrollRun>(
                Builders<PayrollRun>.IndexKeys.Ascending(r => r.PeriodCode).Ascending(r => r.PayFrequency),
                new CreateIndexOptions { Unique = true, Name = "ux_payroll_run_period_freq" }));
            _items.Indexes.CreateOne(new CreateIndexModel<PayrollItem>(
                Builders<PayrollItem>.IndexKeys.Ascending(i => i.PayrollRunId).Ascending(i => i.EmployeeId),
                new CreateIndexOptions { Unique = true, Name = "ux_payroll_item_run_emp" }));
            _structures.Indexes.CreateOne(new CreateIndexModel<SalaryStructure>(
                Builders<SalaryStructure>.IndexKeys.Ascending(s => s.EmployeeId).Ascending(s => s.IsActive),
                new CreateIndexOptions { Name = "ix_salary_struct_emp_active" }));
        }
        catch { }
    }

    private static decimal RoundMoney(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static decimal CalculateProgressiveTax(decimal taxableIncome, List<TaxBracket> brackets)
    {
        if (taxableIncome <= 0 || brackets.Count == 0) return 0m;
        decimal tax = 0m;
        foreach (var b in brackets.OrderBy(x => x.MinAmount))
        {
            if (taxableIncome <= b.MinAmount) continue;
            var upper = b.MaxAmount ?? taxableIncome;
            var slice = Math.Min(taxableIncome, upper) - b.MinAmount;
            if (slice > 0)
            {
                tax += slice * (b.RatePercent / 100m);
            }
        }
        return RoundMoney(tax);
    }

    private (decimal Rate, DateOnly Date, string Source) ResolveExchangeRate(string fromCurrency, string toCurrency, DateOnly asOfDate)
    {
        var from = fromCurrency.Trim().ToUpperInvariant();
        var to = toCurrency.Trim().ToUpperInvariant();
        if (from == to) return (1.0m, asOfDate, "Identity");

        var rate = _rates.Find(r => r.FromCurrency == from && r.ToCurrency == to && r.EffectiveDate <= asOfDate)
            .SortByDescending(r => r.EffectiveDate)
            .FirstOrDefault();

        return rate is not null
            ? (rate.Rate, rate.EffectiveDate, rate.Source)
            : (1.0m, asOfDate, "Fallback-MissingRate");
    }

    public List<PayrollRuleConfig> GetRules() => _rules.Find(FilterDefinition<PayrollRuleConfig>.Empty).SortBy(r => r.Country).ThenByDescending(r => r.EffectiveDate).ToList();

    public PayrollRuleConfig CreateRule(PayrollRuleConfig rule)
    {
        rule.Id = _store.AllocateNextId("payroll_rules");
        rule.Currency = rule.Currency.Trim().ToUpperInvariant();
        rule.Country = rule.Country.Trim();
        _rules.InsertOne(rule);
        return rule;
    }

    public List<ExchangeRateRecord> GetExchangeRates() => _rates.Find(FilterDefinition<ExchangeRateRecord>.Empty).SortByDescending(r => r.EffectiveDate).ToList();

    public ExchangeRateRecord CreateExchangeRate(ExchangeRateRecord rate)
    {
        rate.Id = _store.AllocateNextId("exchange_rates");
        rate.FromCurrency = rate.FromCurrency.Trim().ToUpperInvariant();
        rate.ToCurrency = rate.ToCurrency.Trim().ToUpperInvariant();
        rate.CreatedAtUtc = DateTime.UtcNow;
        _rates.InsertOne(rate);
        return rate;
    }

    public List<SalaryStructure> GetSalaryStructures(int? employeeId = null)
    {
        var filter = employeeId.HasValue
            ? Builders<SalaryStructure>.Filter.Eq(s => s.EmployeeId, employeeId.Value)
            : FilterDefinition<SalaryStructure>.Empty;
        return _structures.Find(filter).SortByDescending(s => s.EffectiveDate).ToList();
    }

    public SalaryStructure UpsertSalaryStructure(SalaryStructure input)
    {
        _structures.UpdateMany(
            s => s.EmployeeId == input.EmployeeId && s.IsActive,
            Builders<SalaryStructure>.Update.Set(s => s.IsActive, false));

        input.Id = _store.AllocateNextId("salary_structures");
        input.Currency = input.Currency.Trim().ToUpperInvariant();
        input.IsActive = true;
        _structures.InsertOne(input);
        return input;
    }

    public List<PayrollRun> GetRuns() => _runs.Find(FilterDefinition<PayrollRun>.Empty).SortByDescending(r => r.Year).ThenByDescending(r => r.Month).ToList();

    public PayrollRun? GetRunById(int id) => _runs.Find(r => r.Id == id).FirstOrDefault();

    public List<PayrollItem> GetRunItems(int runId) => _items.Find(i => i.PayrollRunId == runId).SortBy(i => i.EmployeeId).ToList();

    public List<PayrollItem> GetEmployeePayslips(int employeeId) =>
        _items.Find(i => i.EmployeeId == employeeId).SortByDescending(i => i.CreatedAtUtc).ToList();

    public PayrollItem? GetItemById(int itemId) => _items.Find(i => i.Id == itemId).FirstOrDefault();

    public (PayrollRun? Run, string? Error, int StatusCode) GeneratePayrollRun(GeneratePayrollRunRequest req, int actorUserId)
    {
        var periodCode = $"{req.Year:D4}-{req.Month:D2}";
        var existing = _runs.Find(r => r.PeriodCode == periodCode && r.PayFrequency == req.PayFrequency).FirstOrDefault();
        if (existing is not null && (existing.Status == PayrollRunStatus.Approved || existing.Status == PayrollRunStatus.Paid))
        {
            return (null, $"Payroll run for {periodCode} ({req.PayFrequency}) is already finalized and cannot be modified.", 409);
        }

        if (existing is not null)
        {
            return (null, $"Payroll run for {periodCode} ({req.PayFrequency}) already exists (ID #{existing.Id}).", 409);
        }

        var settings = _store.GetCompanySettings();
        var baseCurrency = string.IsNullOrWhiteSpace(settings.DefaultCurrency) ? "USD" : settings.DefaultCurrency.ToUpperInvariant();
        var periodStart = new DateOnly(req.Year, req.Month, 1);
        var periodEnd = periodStart.AddMonths(1).AddDays(-1);

        var activeEmployees = _employees.Find(e =>
            e.Status != EmployeeStatus.Inactive &&
            e.Status != EmployeeStatus.Terminated &&
            e.Status != EmployeeStatus.Resigned).ToList();

        var run = new PayrollRun
        {
            Id = _store.AllocateNextId("payroll_runs"),
            PeriodCode = periodCode,
            Year = req.Year,
            Month = req.Month,
            PayFrequency = req.PayFrequency,
            BaseCurrency = baseCurrency,
            Status = req.SubmitForApproval ? PayrollRunStatus.PendingApproval : PayrollRunStatus.Draft,
            CreatedByUserId = actorUserId,
            CreatedAtUtc = DateTime.UtcNow
        };

        // Batch-load all reference data once to avoid N+1 MongoDB round-trips per employee.
        var allRules = _rules.Find(r => r.IsActive && r.EffectiveDate <= periodEnd)
            .SortByDescending(r => r.EffectiveDate)
            .ToList();
        var defaultRule = allRules.FirstOrDefault();

        var activeStructuresByEmp = _structures.Find(s => s.IsActive)
            .ToList()
            .GroupBy(s => s.EmployeeId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.EffectiveDate).First());

        var otByEmp = _attendance.Find(a => a.Date >= periodStart && a.Date <= periodEnd && a.OvertimeMinutes > 0)
            .ToList()
            .GroupBy(a => a.EmployeeId)
            .ToDictionary(g => g.Key, g => g.Sum(a => a.OvertimeMinutes));

        var unpaidLeavesByEmp = _leaves.Find(l =>
                l.LeaveType == LeaveType.Unpaid &&
                l.Status == LeaveStatus.Approved &&
                l.StartDate <= periodEnd &&
                l.EndDate >= periodStart)
            .ToList()
            .GroupBy(l => l.EmployeeId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var allRates = _rates.Find(r => r.EffectiveDate <= periodEnd)
            .SortByDescending(r => r.EffectiveDate)
            .ToList();

        var firstItemId = _store.AllocateIdBlock("payroll_items", activeEmployees.Count);
        var itemsToInsert = new List<PayrollItem>(activeEmployees.Count);
        decimal totalGrossBase = 0m, totalNetBase = 0m, totalTaxBase = 0m;

        for (var i = 0; i < activeEmployees.Count; i++)
        {
            var emp = activeEmployees[i];
            var country = string.IsNullOrWhiteSpace(emp.Country) ? "United States" : emp.Country;
            var rule = allRules.FirstOrDefault(r => r.Country == country) ?? defaultRule;

            activeStructuresByEmp.TryGetValue(emp.Id, out var structure);
            var currency = structure?.Currency ?? rule?.Currency ?? (string.IsNullOrWhiteSpace(emp.PayrollCurrency) ? baseCurrency : emp.PayrollCurrency);
            var baseMonthly = structure is not null ? structure.BaseSalaryMonthly : RoundMoney(emp.Salary / 12m);

            decimal allowancesTotal = 0m, taxableAllowances = 0m, otherDeductions = 0m;
            if (structure is not null)
            {
                foreach (var a in structure.Allowances)
                {
                    var amt = a.IsPercentageOfBase ? RoundMoney(baseMonthly * (a.Amount / 100m)) : RoundMoney(a.Amount);
                    allowancesTotal += amt;
                    if (a.IsTaxable) taxableAllowances += amt;
                }
                foreach (var d in structure.Deductions)
                {
                    otherDeductions += d.IsPercentageOfBase ? RoundMoney(baseMonthly * (d.Amount / 100m)) : RoundMoney(d.Amount);
                }
            }

            // Attendance overtime integration (from batch map)
            otByEmp.TryGetValue(emp.Id, out var overtimeMin);
            var workDays = rule?.StandardWorkingDaysPerMonth > 0 ? rule.StandardWorkingDaysPerMonth : 22;
            var hrsPerDay = rule?.StandardHoursPerDay > 0 ? rule.StandardHoursPerDay : 8;
            var hourlyRate = baseMonthly / (workDays * hrsPerDay);
            var overtimeMultiplier = rule?.OvertimeMultiplier ?? 1.5m;
            var overtimePay = RoundMoney((overtimeMin / 60m) * hourlyRate * overtimeMultiplier);

            // Unpaid leave integration (from batch map)
            decimal unpaidDays = 0m;
            if (unpaidLeavesByEmp.TryGetValue(emp.Id, out var empUnpaidLeaves))
            {
                foreach (var ul in empUnpaidLeaves)
                {
                    var s = ul.StartDate < periodStart ? periodStart : ul.StartDate;
                    var e = ul.EndDate > periodEnd ? periodEnd : ul.EndDate;
                    unpaidDays += ul.IsHalfDay ? 0.5m : Math.Max(1, e.DayNumber - s.DayNumber + 1);
                }
            }
            var dailyRate = baseMonthly / workDays;
            var unpaidDeduction = RoundMoney(unpaidDays * dailyRate);

            var gross = RoundMoney(baseMonthly + allowancesTotal + overtimePay - unpaidDeduction);
            var taxableGross = Math.Max(0m, baseMonthly + taxableAllowances + overtimePay - unpaidDeduction);
            var tax = rule is not null ? CalculateProgressiveTax(taxableGross, rule.TaxBrackets) : 0m;
            var empContrib = rule is not null ? RoundMoney(gross * (rule.EmployeeContributionPercent / 100m)) : 0m;
            var erContrib = rule is not null ? RoundMoney(gross * (rule.EmployerContributionPercent / 100m)) : 0m;
            var totalDeductions = RoundMoney(tax + empContrib + otherDeductions);
            var net = RoundMoney(Math.Max(0m, gross - totalDeductions));

            var fromCurr = currency.Trim().ToUpperInvariant();
            decimal fxRate = 1.0m;
            var fxDate = periodEnd;
            var fxSource = "Identity";
            if (fromCurr != baseCurrency)
            {
                var matchedRate = allRates.FirstOrDefault(r => r.FromCurrency == fromCurr && r.ToCurrency == baseCurrency);
                if (matchedRate is not null)
                {
                    fxRate = matchedRate.Rate;
                    fxDate = matchedRate.EffectiveDate;
                    fxSource = matchedRate.Source;
                }
                else
                {
                    fxSource = "Fallback-MissingRate";
                }
            }

            var grossBase = RoundMoney(gross * fxRate);
            var netBase = RoundMoney(net * fxRate);
            var taxBase = RoundMoney(tax * fxRate);

            totalGrossBase += grossBase;
            totalNetBase += netBase;
            totalTaxBase += taxBase;

            itemsToInsert.Add(new PayrollItem
            {
                Id = firstItemId + i,
                PayrollRunId = run.Id,
                EmployeeId = emp.Id,
                EmployeeCode = emp.EmployeeCode,
                EmployeeName = $"{emp.FirstName} {emp.LastName}".Trim(),
                Country = country,
                Currency = currency,
                ExchangeRateUsed = fxRate,
                ExchangeRateDate = fxDate,
                ExchangeRateSource = fxSource,
                BaseSalary = baseMonthly,
                AllowancesTotal = allowancesTotal,
                OvertimeMinutes = overtimeMin,
                OvertimePay = overtimePay,
                UnpaidLeaveDays = unpaidDays,
                UnpaidLeaveDeduction = unpaidDeduction,
                GrossSalary = gross,
                TaxAmount = tax,
                StatutoryContribution = empContrib,
                EmployerContribution = erContrib,
                DeductionsTotal = totalDeductions,
                NetSalary = net,
                NetSalaryInBaseCurrency = netBase,
                RuleIdSnapshot = rule?.Id,
                RuleEffectiveDateSnapshot = rule?.EffectiveDate,
                IsFinalized = false,
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        run.TotalGrossBaseCurrency = RoundMoney(totalGrossBase);
        run.TotalNetBaseCurrency = RoundMoney(totalNetBase);
        run.TotalTaxBaseCurrency = RoundMoney(totalTaxBase);
        run.ItemCount = itemsToInsert.Count;

        if (req.SubmitForApproval)
        {
            var wf = _workflowService.StartInstance("Payroll", "PayrollRun", run.Id, null, actorUserId);
            run.ApprovalInstanceId = wf?.Id;
        }

        _runs.InsertOne(run);
        if (itemsToInsert.Count > 0) _items.InsertMany(itemsToInsert);

        return (run, null, 200);
    }

    public (PayrollRun? Run, string? Error, int StatusCode) ReviewRunAtomic(int runId, ReviewPayrollRunRequest req)
    {
        var filter = Builders<PayrollRun>.Filter.And(
            Builders<PayrollRun>.Filter.Eq(r => r.Id, runId),
            Builders<PayrollRun>.Filter.In(r => r.Status, [PayrollRunStatus.Draft, PayrollRunStatus.PendingApproval]));

        var isFinalizing = req.Status == PayrollRunStatus.Approved || req.Status == PayrollRunStatus.Paid;
        var update = Builders<PayrollRun>.Update
            .Set(r => r.Status, req.Status)
            .Set(r => r.FinalizedAtUtc, isFinalizing ? DateTime.UtcNow : null);

        var updated = _runs.FindOneAndUpdate(
            filter,
            update,
            new FindOneAndUpdateOptions<PayrollRun> { ReturnDocument = ReturnDocument.After });

        if (updated is null)
        {
            var exists = GetRunById(runId);
            if (exists is null) return (null, null, 404);
            return (null, $"Payroll run is already finalized ({exists.Status}) and cannot be modified.", 409);
        }

        if (isFinalizing)
        {
            _items.UpdateMany(i => i.PayrollRunId == runId, Builders<PayrollItem>.Update.Set(i => i.IsFinalized, true));
        }

        return (updated, null, 200);
    }

    public string RenderPayslipHtml(PayrollItem item, PayrollRun? run)
    {
        var settings = _store.GetCompanySettings();
        return $$"""
            <!DOCTYPE html>
            <html>
            <head><meta charset="utf-8"><title>Payslip {{WebUtility.HtmlEncode(item.EmployeeCode)}} {{run?.PeriodCode}}</title>
            <style>body{font-family:Arial,sans-serif;max-width:720px;margin:24px auto;color:#111}table{width:100%;border-collapse:collapse;margin-top:16px}th,td{border:1px solid #ddd;padding:8px;text-align:left}.num{text-align:right}</style>
            </head>
            <body>
              <h2>{{WebUtility.HtmlEncode(settings.CompanyName)}} — Payslip</h2>
              <p><strong>Period:</strong> {{WebUtility.HtmlEncode(run?.PeriodCode ?? "N/A")}} &nbsp;|&nbsp; <strong>Status:</strong> {{WebUtility.HtmlEncode(run?.Status.ToString() ?? "")}}</p>
              <p><strong>Employee:</strong> {{WebUtility.HtmlEncode(item.EmployeeName)}} ({{WebUtility.HtmlEncode(item.EmployeeCode)}}) &nbsp;|&nbsp; <strong>Country:</strong> {{WebUtility.HtmlEncode(item.Country)}}</p>
              <table>
                <tr><th>Component</th><th class="num">Amount ({{WebUtility.HtmlEncode(item.Currency)}})</th></tr>
                <tr><td>Base Salary</td><td class="num">{{item.BaseSalary:N2}}</td></tr>
                <tr><td>Allowances</td><td class="num">{{item.AllowancesTotal:N2}}</td></tr>
                <tr><td>Overtime Pay ({{item.OvertimeMinutes}} min)</td><td class="num">{{item.OvertimePay:N2}}</td></tr>
                <tr><td>Unpaid Leave Deduction ({{item.UnpaidLeaveDays}} days)</td><td class="num">-{{item.UnpaidLeaveDeduction:N2}}</td></tr>
                <tr><th>Gross Salary</th><th class="num">{{item.GrossSalary:N2}}</th></tr>
                <tr><td>Income Tax</td><td class="num">-{{item.TaxAmount:N2}}</td></tr>
                <tr><td>Statutory Contribution</td><td class="num">-{{item.StatutoryContribution:N2}}</td></tr>
                <tr><th>Net Salary</th><th class="num">{{item.NetSalary:N2}}</th></tr>
              </table>
              <p style="font-size:12px;color:#555;margin-top:16px">FX Rate: {{item.ExchangeRateUsed}} ({{item.ExchangeRateSource}}, {{item.ExchangeRateDate:yyyy-MM-dd}}) · Rule Snapshot: #{{item.RuleIdSnapshot}} ({{item.RuleEffectiveDateSnapshot:yyyy-MM-dd}})</p>
            </body>
            </html>
            """;
    }
}
