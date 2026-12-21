using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace HrManagement.Backend.Services;

public sealed class LeaveManagementService
{
    private readonly HrDataStore _store;
    private readonly ApprovalWorkflowService _workflowService;
    private readonly IMongoCollection<LeaveTypeDefinition> _leaveTypes;
    private readonly IMongoCollection<LeaveBalance> _balances;
    private readonly IMongoCollection<HolidayRecord> _holidays;
    private readonly IMongoCollection<LeaveRequest> _leaves;
    private readonly IMongoCollection<Employee> _employees;

    public LeaveManagementService(
        IOptions<MongoDbSettings> options,
        HrDataStore store,
        ApprovalWorkflowService workflowService)
    {
        _store = store;
        _workflowService = workflowService;
        var client = new MongoClient(options.Value.ConnectionString);
        var db = client.GetDatabase(options.Value.DatabaseName);

        _leaveTypes = db.GetCollection<LeaveTypeDefinition>("leave_types");
        _balances = db.GetCollection<LeaveBalance>("leave_balances");
        _holidays = db.GetCollection<HolidayRecord>("holidays");
        _leaves = db.GetCollection<LeaveRequest>("leave_requests");
        _employees = db.GetCollection<Employee>("employees");

        SeedDefaults();
        EnsureIndexes();
    }

    private void SeedDefaults()
    {
        if (_leaveTypes.CountDocuments(FilterDefinition<LeaveTypeDefinition>.Empty) == 0)
        {
            _leaveTypes.InsertMany([
                new LeaveTypeDefinition { Id = _store.AllocateNextId("leave_types"), Name = "Annual Leave", Code = "ANNUAL", AnnualQuotaDays = 20, IsPaid = true, AllowHalfDay = true },
                new LeaveTypeDefinition { Id = _store.AllocateNextId("leave_types"), Name = "Sick Leave", Code = "SICK", AnnualQuotaDays = 10, IsPaid = true, AllowHalfDay = true },
                new LeaveTypeDefinition { Id = _store.AllocateNextId("leave_types"), Name = "Personal Leave", Code = "PERSONAL", AnnualQuotaDays = 5, IsPaid = true, AllowHalfDay = true },
                new LeaveTypeDefinition { Id = _store.AllocateNextId("leave_types"), Name = "Parental Leave", Code = "PARENTAL", AnnualQuotaDays = 60, IsPaid = true, AllowHalfDay = false },
                new LeaveTypeDefinition { Id = _store.AllocateNextId("leave_types"), Name = "Unpaid Leave", Code = "UNPAID", AnnualQuotaDays = 365, IsPaid = false, AllowHalfDay = true }
            ]);
        }

        if (_holidays.CountDocuments(FilterDefinition<HolidayRecord>.Empty) == 0)
        {
            var year = DateTime.UtcNow.Year;
            _holidays.InsertMany([
                new HolidayRecord { Id = _store.AllocateNextId("holidays"), Name = "New Year's Day", Date = new DateOnly(year, 1, 1), Country = "United States" },
                new HolidayRecord { Id = _store.AllocateNextId("holidays"), Name = "Independence Day", Date = new DateOnly(year, 7, 4), Country = "United States" },
                new HolidayRecord { Id = _store.AllocateNextId("holidays"), Name = "Christmas Day", Date = new DateOnly(year, 12, 25), Country = "United States" }
            ]);
        }
    }

    private void EnsureIndexes()
    {
        try
        {
            _leaveTypes.Indexes.CreateOne(new CreateIndexModel<LeaveTypeDefinition>(
                Builders<LeaveTypeDefinition>.IndexKeys.Ascending(t => t.Code),
                new CreateIndexOptions { Unique = true, Name = "ux_leave_types_code" }));
            _balances.Indexes.CreateOne(new CreateIndexModel<LeaveBalance>(
                Builders<LeaveBalance>.IndexKeys.Ascending(b => b.EmployeeId).Ascending(b => b.LeaveTypeId).Ascending(b => b.Year),
                new CreateIndexOptions { Unique = true, Name = "ux_leave_bal_emp_type_year" }));
        }
        catch { }
    }

    public List<LeaveTypeDefinition> GetLeaveTypes() => _leaveTypes.Find(FilterDefinition<LeaveTypeDefinition>.Empty).SortBy(t => t.Id).ToList();

    public (LeaveTypeDefinition? Type, string? Error) CreateLeaveType(LeaveTypeDefinition req)
    {
        req.Code = req.Code.Trim().ToUpperInvariant();
        if (_leaveTypes.CountDocuments(t => t.Code == req.Code) > 0)
        {
            return (null, $"Leave type code '{req.Code}' already exists.");
        }
        req.Id = _store.AllocateNextId("leave_types");
        req.Name = req.Name.Trim();
        _leaveTypes.InsertOne(req);
        return (req, null);
    }

    public List<HolidayRecord> GetHolidays(int? year = null)
    {
        var list = _holidays.Find(FilterDefinition<HolidayRecord>.Empty).SortBy(h => h.Date).ToList();
        return year.HasValue ? list.Where(h => h.Date.Year == year.Value).ToList() : list;
    }

    public HolidayRecord CreateHoliday(HolidayRecord h)
    {
        h.Id = _store.AllocateNextId("holidays");
        h.Name = h.Name.Trim();
        _holidays.InsertOne(h);
        return h;
    }

    public bool DeleteHoliday(int id) => _holidays.DeleteOne(h => h.Id == id).DeletedCount > 0;

    public List<LeaveBalance> GetOrInitBalances(int employeeId, int year)
    {
        var types = _leaveTypes.Find(t => t.IsActive).ToList();
        foreach (var t in types)
        {
            var existing = _balances.Find(b => b.EmployeeId == employeeId && b.LeaveTypeId == t.Id && b.Year == year).FirstOrDefault();
            if (existing is not null) continue;
            try
            {
                _balances.InsertOne(new LeaveBalance
                {
                    Id = _store.AllocateNextId("leave_balances"),
                    EmployeeId = employeeId,
                    LeaveTypeId = t.Id,
                    LeaveTypeCode = t.Code,
                    LeaveTypeName = t.Name,
                    Year = year,
                    AllocatedDays = t.AnnualQuotaDays,
                    UsedDays = 0,
                    PendingDays = 0
                });
            }
            catch (MongoWriteException) { }
        }
        return _balances.Find(b => b.EmployeeId == employeeId && b.Year == year).SortBy(b => b.LeaveTypeId).ToList();
    }

    public decimal CalculateWorkingDays(DateOnly start, DateOnly end, bool isHalfDay)
    {
        if (isHalfDay) return 0.5m;
        var settings = _store.GetCompanySettings();
        var workingDayNames = settings.WorkingDays.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var holidayDates = _holidays.Find(h => h.Date >= start && h.Date <= end && !h.IsOptional)
            .Project(h => h.Date)
            .ToList()
            .ToHashSet();

        decimal days = 0;
        for (var d = start; d <= end; d = d.AddDays(1))
        {
            var dayName = d.DayOfWeek.ToString();
            if (!workingDayNames.Contains(dayName)) continue;
            if (holidayDates.Contains(d)) continue;
            days += 1;
        }
        return days;
    }

    public (LeaveRequest? Leave, string? Error, int StatusCode) ApplyLeave(ApplyLeaveExtendedRequest req, int? requesterUserId)
    {
        var emp = _employees.Find(e => e.Id == req.EmployeeId).FirstOrDefault();
        if (emp is null) return (null, "Selected employee does not exist.", 404);
        if (req.EndDate < req.StartDate) return (null, "End date cannot be earlier than start date.", 400);
        if (req.IsHalfDay && req.StartDate != req.EndDate)
        {
            return (null, "Half-day leave must have the same start and end date.", 400);
        }

        // Overlapping leave check
        var overlap = _leaves.Find(l =>
            l.EmployeeId == req.EmployeeId &&
            (l.Status == LeaveStatus.Pending || l.Status == LeaveStatus.Approved) &&
            l.StartDate <= req.EndDate &&
            l.EndDate >= req.StartDate).Any();
        if (overlap)
        {
            return (null, "You already have a pending or approved leave overlapping these dates.", 409);
        }

        var leaveTypeDef = req.LeaveTypeId.HasValue
            ? _leaveTypes.Find(t => t.Id == req.LeaveTypeId.Value).FirstOrDefault()
            : _leaveTypes.Find(t => t.Code == req.LeaveType.ToString().ToUpperInvariant()).FirstOrDefault();

        var workingDays = CalculateWorkingDays(req.StartDate, req.EndDate, req.IsHalfDay);
        if (workingDays <= 0)
        {
            return (null, "Selected date range contains only holidays or weekly offs.", 400);
        }

        var year = req.StartDate.Year;
        if (leaveTypeDef is not null && leaveTypeDef.IsPaid)
        {
            GetOrInitBalances(req.EmployeeId, year);
            var balFilter = Builders<LeaveBalance>.Filter.And(
                Builders<LeaveBalance>.Filter.Eq(b => b.EmployeeId, req.EmployeeId),
                Builders<LeaveBalance>.Filter.Eq(b => b.LeaveTypeId, leaveTypeDef.Id),
                Builders<LeaveBalance>.Filter.Eq(b => b.Year, year));

            // Atomic reservation checking sufficient balance
            var bal = _balances.Find(balFilter).FirstOrDefault();
            if (bal is null || (bal.AllocatedDays - bal.UsedDays - bal.PendingDays) < workingDays)
            {
                return (null, $"Insufficient {leaveTypeDef.Name} balance. Requested {workingDays} day(s), available {bal?.AvailableDays ?? 0}.", 400);
            }

            var reserved = _balances.FindOneAndUpdate(
                balFilter,
                Builders<LeaveBalance>.Update.Inc(b => b.PendingDays, workingDays),
                new FindOneAndUpdateOptions<LeaveBalance> { ReturnDocument = ReturnDocument.After });
            if (reserved is not null && (reserved.AllocatedDays - reserved.UsedDays - reserved.PendingDays) < 0)
            {
                // Roll back reservation if concurrent request exceeded balance
                _balances.UpdateOne(balFilter, Builders<LeaveBalance>.Update.Inc(b => b.PendingDays, -workingDays));
                return (null, $"Insufficient {leaveTypeDef.Name} balance due to a concurrent request.", 409);
            }
        }

        var leaveId = _store.AllocateNextId("leave_requests");
        var wfInstance = _workflowService.StartInstance("Leave", "LeaveRequest", leaveId, req.EmployeeId, requesterUserId, emp.DepartmentId);

        var leave = new LeaveRequest
        {
            Id = leaveId,
            EmployeeId = req.EmployeeId,
            LeaveType = req.LeaveType,
            LeaveTypeId = leaveTypeDef?.Id,
            StartDate = req.StartDate,
            EndDate = req.EndDate,
            IsHalfDay = req.IsHalfDay,
            HalfDaySession = req.HalfDaySession,
            CalculatedDays = workingDays,
            SupportingDocumentUrl = req.SupportingDocumentUrl?.Trim(),
            ApprovalInstanceId = wfInstance?.Id,
            Reason = req.Reason.Trim(),
            Status = LeaveStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };
        _leaves.InsertOne(leave);
        return (leave, null, 200);
    }

    public (LeaveRequest? Leave, string? Error, int StatusCode) CancelLeave(int leaveId, int actorUserId, string actorEmail, string actorRole)
    {
        var leave = _leaves.FindOneAndUpdate(
            l => l.Id == leaveId && l.Status == LeaveStatus.Pending,
            Builders<LeaveRequest>.Update
                .Set(l => l.Status, LeaveStatus.Rejected)
                .Set(l => l.CancelledAtUtc, DateTime.UtcNow)
                .Set(l => l.ReviewerNote, "Cancelled by requester."),
            new FindOneAndUpdateOptions<LeaveRequest> { ReturnDocument = ReturnDocument.After });

        if (leave is null)
        {
            return (null, "Only pending leave requests can be cancelled.", 409);
        }

        ReleasePendingBalance(leave);
        if (leave.ApprovalInstanceId.HasValue)
        {
            _workflowService.PerformAction(leave.ApprovalInstanceId.Value, ApprovalActionType.Cancelled, actorUserId, actorEmail, actorRole, "Cancelled by requester.");
        }
        return (leave, null, 200);
    }

    public void FinalizeLeaveBalance(LeaveRequest leave, bool approved)
    {
        if (!leave.LeaveTypeId.HasValue || !leave.CalculatedDays.HasValue) return;
        var days = leave.CalculatedDays.Value;
        var year = leave.StartDate.Year;
        var filter = Builders<LeaveBalance>.Filter.And(
            Builders<LeaveBalance>.Filter.Eq(b => b.EmployeeId, leave.EmployeeId),
            Builders<LeaveBalance>.Filter.Eq(b => b.LeaveTypeId, leave.LeaveTypeId.Value),
            Builders<LeaveBalance>.Filter.Eq(b => b.Year, year));

        var update = approved
            ? Builders<LeaveBalance>.Update.Inc(b => b.PendingDays, -days).Inc(b => b.UsedDays, days)
            : Builders<LeaveBalance>.Update.Inc(b => b.PendingDays, -days);

        _balances.UpdateOne(filter, update);
    }

    private void ReleasePendingBalance(LeaveRequest leave) => FinalizeLeaveBalance(leave, approved: false);
}

