using System.Text.Json;
using System.Text.Json.Serialization;
using HrManagement.Backend.Models;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace HrManagement.Backend.Data;

internal sealed class DateOnlyBsonSerializer : StructSerializerBase<DateOnly>
{
    public override void Serialize(BsonSerializationContext context, BsonSerializationArgs args, DateOnly value)
    {
        context.Writer.WriteString(value.ToString("yyyy-MM-dd"));
    }

    public override DateOnly Deserialize(BsonDeserializationContext context, BsonDeserializationArgs args)
    {
        var raw = context.Reader.ReadString();
        return DateOnly.Parse(raw);
    }
}

internal sealed class SequenceCounter
{
    [BsonId]
    public string Name { get; set; } = string.Empty;
    public int Value { get; set; }
}

internal sealed class LegacySnapshot
{
    public List<Department> Departments { get; set; } = [];
    public List<Employee> Employees { get; set; } = [];
    public List<AttendanceRecord> AttendanceRecords { get; set; } = [];
    public List<LeaveRequest> LeaveRequests { get; set; } = [];
}

public class HrDataStore
{
    private readonly IMongoCollection<Department> _departments;
    private readonly IMongoCollection<Employee> _employees;
    private readonly IMongoCollection<AttendanceRecord> _attendance;
    private readonly IMongoCollection<LeaveRequest> _leaves;
    private readonly IMongoCollection<AppUser> _users;
    private readonly IMongoCollection<OtpRecord> _otps;
    private readonly IMongoCollection<SequenceCounter> _counters;
    private readonly IMongoCollection<RoleDefinition> _roles;
    private readonly IMongoCollection<PermissionDefinition> _permissions;
    private readonly IMongoCollection<RefreshTokenRecord> _refreshTokens;
    private readonly IMongoCollection<AuditLog> _auditLogs;
    private readonly IMongoCollection<CompanySettings> _companySettings;
    private readonly IMongoCollection<Designation> _designations;
    private readonly IMongoCollection<EmployeeHistoryEntry> _employeeHistory;

    static HrDataStore()
    {
        BsonSerializer.TryRegisterSerializer(new DateOnlyBsonSerializer());
        var pack = new ConventionPack { new EnumRepresentationConvention(BsonType.String) };
        ConventionRegistry.Register("HrEnumStringConvention", pack, _ => true);
    }

    public HrDataStore(IOptions<MongoDbSettings> options, IWebHostEnvironment env)
    {
        var settings = options.Value;
        var client = new MongoClient(settings.ConnectionString);
        var database = client.GetDatabase(settings.DatabaseName);

        _departments = database.GetCollection<Department>("departments");
        _employees = database.GetCollection<Employee>("employees");
        _attendance = database.GetCollection<AttendanceRecord>("attendance_records");
        _leaves = database.GetCollection<LeaveRequest>("leave_requests");
        _users = database.GetCollection<AppUser>("users");
        _otps = database.GetCollection<OtpRecord>("otp_codes");
        _counters = database.GetCollection<SequenceCounter>("counters");
        _roles = database.GetCollection<RoleDefinition>("roles");
        _permissions = database.GetCollection<PermissionDefinition>("permissions");
        _refreshTokens = database.GetCollection<RefreshTokenRecord>("refresh_tokens");
        _auditLogs = database.GetCollection<AuditLog>("audit_logs");
        _companySettings = database.GetCollection<CompanySettings>("company_settings");
        _designations = database.GetCollection<Designation>("designations");
        _employeeHistory = database.GetCollection<EmployeeHistoryEntry>("employee_history");

        SeedIfEmpty(env);
        EnsureCountersSynced();
        SeedRbacAndCompanySettings();
        SeedDesignationsIfEmpty();
        EnsureIndexes();
    }

    public List<DepartmentViewModel> GetDepartments()
    {
        var departments = _departments.Find(FilterDefinition<Department>.Empty)
            .SortBy(d => d.Name)
            .ToList();
        var employees = _employees.Find(FilterDefinition<Employee>.Empty).ToList();

        return departments
            .Select(d => new DepartmentViewModel
            {
                Id = d.Id,
                Name = d.Name,
                Code = d.Code,
                Description = d.Description,
                ManagerName = d.ManagerName,
                AnnualBudget = d.AnnualBudget,
                EmployeeCount = employees.Count(e => e.DepartmentId == d.Id)
            })
            .ToList();
    }

    public DepartmentViewModel? GetDepartmentById(int id)
    {
        var d = _departments.Find(x => x.Id == id).FirstOrDefault();
        if (d is null) return null;

        var empCount = (int)_employees.CountDocuments(e => e.DepartmentId == id);
        return new DepartmentViewModel
        {
            Id = d.Id,
            Name = d.Name,
            Code = d.Code,
            Description = d.Description,
            ManagerName = d.ManagerName,
            AnnualBudget = d.AnnualBudget,
            EmployeeCount = empCount
        };
    }

    public DepartmentViewModel CreateDepartment(DepartmentRequest request)
    {
        var nextId = GetNextSequence("departments");
        var department = new Department
        {
            Id = nextId,
            Name = request.Name.Trim(),
            Code = request.Code.Trim().ToUpperInvariant(),
            Description = request.Description.Trim(),
            ManagerName = request.ManagerName.Trim(),
            AnnualBudget = request.AnnualBudget
        };

        _departments.InsertOne(department);

        return new DepartmentViewModel
        {
            Id = department.Id,
            Name = department.Name,
            Code = department.Code,
            Description = department.Description,
            ManagerName = department.ManagerName,
            AnnualBudget = department.AnnualBudget,
            EmployeeCount = 0
        };
    }

    public DepartmentViewModel? UpdateDepartment(int id, DepartmentRequest request)
    {
        var existing = _departments.Find(d => d.Id == id).FirstOrDefault();
        if (existing is null) return null;

        existing.Name = request.Name.Trim();
        existing.Code = request.Code.Trim().ToUpperInvariant();
        existing.Description = request.Description.Trim();
        existing.ManagerName = request.ManagerName.Trim();
        existing.AnnualBudget = request.AnnualBudget;

        _departments.ReplaceOne(d => d.Id == id, existing);

        var empCount = (int)_employees.CountDocuments(e => e.DepartmentId == id);
        return new DepartmentViewModel
        {
            Id = existing.Id,
            Name = existing.Name,
            Code = existing.Code,
            Description = existing.Description,
            ManagerName = existing.ManagerName,
            AnnualBudget = existing.AnnualBudget,
            EmployeeCount = empCount
        };
    }

    public (bool Deleted, string? Error) DeleteDepartment(int id)
    {
        var existing = _departments.Find(d => d.Id == id).FirstOrDefault();
        if (existing is null) return (false, null);

        if (_employees.CountDocuments(e => e.DepartmentId == id) > 0)
        {
            return (false, "Cannot delete a department that still has assigned employees.");
        }

        var result = _departments.DeleteOne(d => d.Id == id);
        return (result.DeletedCount > 0, null);
    }

    public PagedEmployeesResult GetEmployeesPaged(
        string? search = null,
        int? departmentId = null,
        EmployeeStatus? status = null,
        int page = 1,
        int pageSize = 20)
    {
        var builder = Builders<Employee>.Filter;
        var filters = new List<FilterDefinition<Employee>>();

        if (departmentId.HasValue)
        {
            filters.Add(builder.Eq(e => e.DepartmentId, departmentId.Value));
        }

        if (status.HasValue)
        {
            filters.Add(builder.Eq(e => e.Status, status.Value));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = new BsonRegularExpression(
                System.Text.RegularExpressions.Regex.Escape(search.Trim()),
                "i");

            filters.Add(builder.Or(
                builder.Regex(e => e.FirstName, pattern),
                builder.Regex(e => e.LastName, pattern),
                builder.Regex(e => e.Email, pattern),
                builder.Regex(e => e.EmployeeCode, pattern),
                builder.Regex(e => e.JobTitle, pattern)));
        }

        var combinedFilter = filters.Count == 0 ? builder.Empty : builder.And(filters);
        var totalCount = (int)_employees.CountDocuments(combinedFilter);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        var clampedPage = Math.Clamp(page, 1, totalPages);

        var departments = _departments.Find(FilterDefinition<Department>.Empty)
            .ToList()
            .ToDictionary(d => d.Id, d => d.Name);

        var items = _employees.Find(combinedFilter)
            .SortByDescending(e => e.Id)
            .Skip((clampedPage - 1) * pageSize)
            .Limit(pageSize)
            .ToList()
            .Select(e => MapEmployeeViewModel(e, departments))
            .ToList();

        return new PagedEmployeesResult
        {
            Items = items,
            TotalCount = totalCount,
            Page = clampedPage,
            PageSize = pageSize,
            TotalPages = totalPages
        };
    }

    public List<EmployeeViewModel> GetEmployees(string? search = null, int? departmentId = null, EmployeeStatus? status = null)
    {
        var departments = _departments.Find(FilterDefinition<Department>.Empty)
            .ToList()
            .ToDictionary(d => d.Id, d => d.Name);

        IEnumerable<Employee> query = _employees.Find(FilterDefinition<Employee>.Empty)
            .SortByDescending(e => e.Id)
            .ToList();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e =>
                e.FirstName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                e.LastName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                e.Email.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                e.EmployeeCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                e.JobTitle.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        if (departmentId.HasValue)
        {
            query = query.Where(e => e.DepartmentId == departmentId.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(e => e.Status == status.Value);
        }

        return query.Select(e => MapEmployeeViewModel(e, departments)).ToList();
    }

    public EmployeeViewModel? GetEmployeeById(int id)
    {
        var employee = _employees.Find(e => e.Id == id).FirstOrDefault();
        if (employee is null) return null;

        var departments = _departments.Find(FilterDefinition<Department>.Empty)
            .ToList()
            .ToDictionary(d => d.Id, d => d.Name);
        return EnrichEmployee(MapEmployeeViewModel(employee, departments));
    }

    public (EmployeeViewModel? Employee, string? Error) CreateEmployee(EmployeeRequest request)
    {
        if (_departments.CountDocuments(d => d.Id == request.DepartmentId) == 0)
        {
            return (null, "Selected department does not exist.");
        }

        if (request.DesignationId.HasValue && _designations.CountDocuments(d => d.Id == request.DesignationId.Value) == 0)
        {
            return (null, "Selected designation does not exist.");
        }

        if (request.ManagerId.HasValue && _employees.CountDocuments(e => e.Id == request.ManagerId.Value) == 0)
        {
            return (null, "Selected manager does not exist.");
        }

        if (request.TeamLeaderId.HasValue && _employees.CountDocuments(e => e.Id == request.TeamLeaderId.Value) == 0)
        {
            return (null, "Selected team leader does not exist.");
        }

        var normalizedEmail = request.Email.Trim();
        var duplicate = _employees.Find(FilterDefinition<Employee>.Empty)
            .ToList()
            .Any(e => e.Email.Equals(normalizedEmail, StringComparison.OrdinalIgnoreCase));
        if (duplicate)
        {
            return (null, "An employee with this email already exists.");
        }

        var nextId = GetNextSequence("employees");
        var employee = new Employee
        {
            Id = nextId,
            EmployeeCode = $"EMP-{nextId:D4}",
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = normalizedEmail,
            PersonalEmail = request.PersonalEmail.Trim(),
            Phone = request.Phone.Trim(),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender.Trim(),
            ProfileImageUrl = request.ProfileImageUrl.Trim(),
            Address = request.Address ?? new EmployeeAddress(),
            EmergencyContacts = request.EmergencyContacts ?? [],
            JobTitle = request.JobTitle.Trim(),
            DepartmentId = request.DepartmentId,
            DesignationId = request.DesignationId,
            TeamName = request.TeamName.Trim(),
            Branch = string.IsNullOrWhiteSpace(request.Branch) ? "Headquarters" : request.Branch.Trim(),
            ManagerId = request.ManagerId,
            TeamLeaderId = request.TeamLeaderId,
            EmploymentType = request.EmploymentType,
            Location = string.IsNullOrWhiteSpace(request.Location) ? "Headquarters" : request.Location.Trim(),
            Country = string.IsNullOrWhiteSpace(request.Country) ? "United States" : request.Country.Trim(),
            PayrollCurrency = string.IsNullOrWhiteSpace(request.PayrollCurrency) ? "USD" : request.PayrollCurrency.Trim().ToUpperInvariant(),
            HireDate = request.HireDate,
            ProbationEndDate = request.ProbationEndDate,
            ConfirmationDate = request.ConfirmationDate,
            Salary = request.Salary,
            Status = request.Status
        };

        _employees.InsertOne(employee);
        return (GetEmployeeById(employee.Id), null);
    }

    public (EmployeeViewModel? Employee, string? Error) UpdateEmployee(int id, EmployeeRequest request)
    {
        var existing = _employees.Find(e => e.Id == id).FirstOrDefault();
        if (existing is null) return (null, null);

        if (_departments.CountDocuments(d => d.Id == request.DepartmentId) == 0)
        {
            return (null, "Selected department does not exist.");
        }

        if (request.DesignationId.HasValue && _designations.CountDocuments(d => d.Id == request.DesignationId.Value) == 0)
        {
            return (null, "Selected designation does not exist.");
        }

        if (request.ManagerId.HasValue && (request.ManagerId.Value == id || _employees.CountDocuments(e => e.Id == request.ManagerId.Value) == 0))
        {
            return (null, "Manager must be a valid different employee.");
        }

        if (request.TeamLeaderId.HasValue && (request.TeamLeaderId.Value == id || _employees.CountDocuments(e => e.Id == request.TeamLeaderId.Value) == 0))
        {
            return (null, "Team Leader must be a valid different employee.");
        }

        var normalizedEmail = request.Email.Trim();
        var duplicate = _employees.Find(e => e.Id != id)
            .ToList()
            .Any(e => e.Email.Equals(normalizedEmail, StringComparison.OrdinalIgnoreCase));
        if (duplicate)
        {
            return (null, "Another employee already uses this email address.");
        }

        existing.FirstName = request.FirstName.Trim();
        existing.LastName = request.LastName.Trim();
        existing.Email = normalizedEmail;
        existing.PersonalEmail = request.PersonalEmail.Trim();
        existing.Phone = request.Phone.Trim();
        existing.DateOfBirth = request.DateOfBirth;
        existing.Gender = request.Gender.Trim();
        existing.ProfileImageUrl = request.ProfileImageUrl.Trim();
        existing.Address = request.Address ?? existing.Address ?? new EmployeeAddress();
        existing.EmergencyContacts = request.EmergencyContacts ?? existing.EmergencyContacts ?? [];
        existing.JobTitle = request.JobTitle.Trim();
        existing.DepartmentId = request.DepartmentId;
        existing.DesignationId = request.DesignationId;
        existing.TeamName = request.TeamName.Trim();
        existing.Branch = string.IsNullOrWhiteSpace(request.Branch) ? existing.Branch : request.Branch.Trim();
        existing.ManagerId = request.ManagerId;
        existing.TeamLeaderId = request.TeamLeaderId;
        existing.EmploymentType = request.EmploymentType;
        existing.Location = string.IsNullOrWhiteSpace(request.Location) ? "Headquarters" : request.Location.Trim();
        existing.Country = string.IsNullOrWhiteSpace(request.Country) ? existing.Country : request.Country.Trim();
        existing.PayrollCurrency = string.IsNullOrWhiteSpace(request.PayrollCurrency) ? existing.PayrollCurrency : request.PayrollCurrency.Trim().ToUpperInvariant();
        existing.HireDate = request.HireDate;
        existing.ProbationEndDate = request.ProbationEndDate;
        existing.ConfirmationDate = request.ConfirmationDate;
        existing.Salary = request.Salary;
        existing.Status = request.Status;

        _employees.ReplaceOne(e => e.Id == id, existing);
        return (GetEmployeeById(id), null);
    }

    public bool DeleteEmployee(int id)
    {
        // Soft-archive to preserve historical attendance, leave, and audit integrity.
        var result = _employees.UpdateOne(
            e => e.Id == id,
            Builders<Employee>.Update.Set(e => e.Status, EmployeeStatus.Inactive));
        return result.MatchedCount > 0;
    }

    public List<AttendanceViewModel> GetAttendance(
        DateOnly? date = null,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        int? employeeId = null)
    {
        var departments = _departments.Find(FilterDefinition<Department>.Empty)
            .ToList()
            .ToDictionary(d => d.Id, d => d.Name);
        var employees = _employees.Find(FilterDefinition<Employee>.Empty)
            .ToList()
            .ToDictionary(e => e.Id);

        IEnumerable<AttendanceRecord> query = _attendance.Find(FilterDefinition<AttendanceRecord>.Empty).ToList();

        if (date.HasValue)
        {
            query = query.Where(a => a.Date == date.Value);
        }
        if (startDate.HasValue)
        {
            query = query.Where(a => a.Date >= startDate.Value);
        }
        if (endDate.HasValue)
        {
            query = query.Where(a => a.Date <= endDate.Value);
        }
        if (employeeId.HasValue)
        {
            query = query.Where(a => a.EmployeeId == employeeId.Value);
        }

        return query
            .OrderByDescending(a => a.Date)
            .ThenByDescending(a => a.Id)
            .Select(a =>
            {
                employees.TryGetValue(a.EmployeeId, out var emp);
                var deptName = emp is not null && departments.TryGetValue(emp.DepartmentId, out var name) ? name : "Unassigned";
                return new AttendanceViewModel
                {
                    Id = a.Id,
                    EmployeeId = a.EmployeeId,
                    Date = a.Date,
                    CheckInTime = a.CheckInTime,
                    CheckOutTime = a.CheckOutTime,
                    CheckInUtc = a.CheckInUtc,
                    CheckOutUtc = a.CheckOutUtc,
                    Timezone = a.Timezone,
                    Method = a.Method,
                    ShiftId = a.ShiftId,
                    ShiftName = a.ShiftName,
                    Breaks = a.Breaks ?? [],
                    TotalBreakMinutes = a.TotalBreakMinutes,
                    WorkedMinutes = a.WorkedMinutes,
                    OvertimeMinutes = a.OvertimeMinutes,
                    IsLate = a.IsLate,
                    LateByMinutes = a.LateByMinutes,
                    EarlyDepartureMinutes = a.EarlyDepartureMinutes,
                    CheckInLocation = a.CheckInLocation,
                    CheckOutLocation = a.CheckOutLocation,
                    Status = a.Status,
                    Notes = a.Notes,
                    EmployeeName = emp is null ? "Unknown Employee" : $"{emp.FirstName} {emp.LastName}",
                    EmployeeCode = emp?.EmployeeCode ?? string.Empty,
                    DepartmentName = deptName
                };
            })
            .ToList();
    }

    public (AttendanceViewModel? Record, string? Error) UpsertAttendance(AttendanceRequest request)
    {
        var emp = _employees.Find(e => e.Id == request.EmployeeId).FirstOrDefault();
        if (emp is null)
        {
            return (null, "Selected employee does not exist.");
        }

        var existing = _attendance.Find(a => a.EmployeeId == request.EmployeeId && a.Date == request.Date)
            .FirstOrDefault();

        if (existing is null)
        {
            existing = new AttendanceRecord
            {
                Id = GetNextSequence("attendance_records"),
                EmployeeId = request.EmployeeId,
                Date = request.Date,
                CheckInTime = request.CheckInTime,
                CheckOutTime = request.CheckOutTime,
                Status = request.Status,
                Notes = request.Notes.Trim()
            };
            _attendance.InsertOne(existing);
        }
        else
        {
            existing.CheckInTime = request.CheckInTime;
            existing.CheckOutTime = request.CheckOutTime;
            existing.Status = request.Status;
            existing.Notes = request.Notes.Trim();
            _attendance.ReplaceOne(a => a.Id == existing.Id, existing);
        }

        var deptName = _departments.Find(d => d.Id == emp.DepartmentId).FirstOrDefault()?.Name ?? "Unassigned";
        return (new AttendanceViewModel
        {
            Id = existing.Id,
            EmployeeId = existing.EmployeeId,
            Date = existing.Date,
            CheckInTime = existing.CheckInTime,
            CheckOutTime = existing.CheckOutTime,
            Status = existing.Status,
            Notes = existing.Notes,
            EmployeeName = $"{emp.FirstName} {emp.LastName}",
            EmployeeCode = emp.EmployeeCode,
            DepartmentName = deptName
        }, null);
    }

    public bool DeleteAttendance(int id)
    {
        var result = _attendance.DeleteOne(a => a.Id == id);
        return result.DeletedCount > 0;
    }

    public (AttendanceViewModel Record, string Action) SelfRecordAttendance(string email, string fullName)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var employee = _employees.Find(FilterDefinition<Employee>.Empty)
            .ToList()
            .FirstOrDefault(e => e.Email.Equals(normalizedEmail, StringComparison.OrdinalIgnoreCase));

        if (employee is null)
        {
            var defaultDept = _departments.Find(FilterDefinition<Department>.Empty)
                .SortBy(d => d.Id)
                .FirstOrDefault();

            var parts = fullName.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            var firstName = parts.Length > 0 ? parts[0] : "Employee";
            var lastName = parts.Length > 1 ? parts[1] : string.Empty;

            var nextEmpId = GetNextSequence("employees");
            employee = new Employee
            {
                Id = nextEmpId,
                EmployeeCode = $"EMP-{nextEmpId:D4}",
                FirstName = firstName,
                LastName = lastName,
                Email = normalizedEmail,
                Phone = string.Empty,
                JobTitle = "Employee",
                DepartmentId = defaultDept?.Id ?? 1,
                Location = "Headquarters",
                HireDate = DateOnly.FromDateTime(DateTime.Today),
                Salary = 0,
                Status = EmployeeStatus.Active
            };
            _employees.InsertOne(employee);
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var nowTime = DateTime.Now.ToString("HH:mm");
        var existing = _attendance.Find(a => a.EmployeeId == employee.Id && a.Date == today).FirstOrDefault();

        string action;
        if (existing is null)
        {
            existing = new AttendanceRecord
            {
                Id = GetNextSequence("attendance_records"),
                EmployeeId = employee.Id,
                Date = today,
                CheckInTime = nowTime,
                CheckOutTime = null,
                Status = AttendanceStatus.Present,
                Notes = "Self check-in"
            };
            _attendance.InsertOne(existing);
            action = "CheckedIn";
        }
        else if (string.IsNullOrEmpty(existing.CheckOutTime))
        {
            existing.CheckOutTime = nowTime;
            _attendance.ReplaceOne(a => a.Id == existing.Id, existing);
            action = "CheckedOut";
        }
        else
        {
            action = "AlreadyCompleted";
        }

        var deptName = _departments.Find(d => d.Id == employee.DepartmentId).FirstOrDefault()?.Name ?? "Unassigned";
        var viewModel = new AttendanceViewModel
        {
            Id = existing.Id,
            EmployeeId = existing.EmployeeId,
            Date = existing.Date,
            CheckInTime = existing.CheckInTime,
            CheckOutTime = existing.CheckOutTime,
            Status = existing.Status,
            Notes = existing.Notes,
            EmployeeName = $"{employee.FirstName} {employee.LastName}".Trim(),
            EmployeeCode = employee.EmployeeCode,
            DepartmentName = deptName
        };

        return (viewModel, action);
    }

    public List<LeaveRequestViewModel> GetLeaveRequests(LeaveStatus? status = null, int? employeeId = null)
    {
        var departments = _departments.Find(FilterDefinition<Department>.Empty)
            .ToList()
            .ToDictionary(d => d.Id, d => d.Name);
        var employees = _employees.Find(FilterDefinition<Employee>.Empty)
            .ToList()
            .ToDictionary(e => e.Id);

        IEnumerable<LeaveRequest> query = _leaves.Find(FilterDefinition<LeaveRequest>.Empty).ToList();
        if (status.HasValue)
        {
            query = query.Where(l => l.Status == status.Value);
        }
        if (employeeId.HasValue)
        {
            query = query.Where(l => l.EmployeeId == employeeId.Value);
        }

        return query
            .OrderByDescending(l => l.CreatedAtUtc)
            .ThenByDescending(l => l.Id)
            .Select(l => MapLeaveViewModel(l, employees, departments))
            .ToList();
    }

    public (LeaveRequestViewModel? Leave, string? Error) CreateLeaveRequest(CreateLeaveRequest request)
    {
        var emp = _employees.Find(e => e.Id == request.EmployeeId).FirstOrDefault();
        if (emp is null)
        {
            return (null, "Selected employee does not exist.");
        }

        if (request.EndDate < request.StartDate)
        {
            return (null, "End date cannot be earlier than start date.");
        }

        var leave = new LeaveRequest
        {
            Id = GetNextSequence("leave_requests"),
            EmployeeId = request.EmployeeId,
            LeaveType = request.LeaveType,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            Reason = request.Reason.Trim(),
            Status = LeaveStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };

        _leaves.InsertOne(leave);

        var departments = _departments.Find(FilterDefinition<Department>.Empty)
            .ToList()
            .ToDictionary(d => d.Id, d => d.Name);
        var employees = _employees.Find(FilterDefinition<Employee>.Empty)
            .ToList()
            .ToDictionary(e => e.Id);
        return (MapLeaveViewModel(leave, employees, departments), null);
    }

    public (LeaveRequestViewModel? Leave, string? Error) ReviewLeaveRequestAtomic(int id, ReviewLeaveRequest request)
    {
        var filter = Builders<LeaveRequest>.Filter.And(
            Builders<LeaveRequest>.Filter.Eq(l => l.Id, id),
            Builders<LeaveRequest>.Filter.Eq(l => l.Status, LeaveStatus.Pending));

        var update = Builders<LeaveRequest>.Update
            .Set(l => l.Status, request.Status)
            .Set(l => l.ReviewedBy, string.IsNullOrWhiteSpace(request.ReviewedBy) ? "HR Admin" : request.ReviewedBy.Trim())
            .Set(l => l.ReviewerNote, request.ReviewerNote?.Trim());

        var updated = _leaves.FindOneAndUpdate(
            filter,
            update,
            new FindOneAndUpdateOptions<LeaveRequest> { ReturnDocument = ReturnDocument.After });

        if (updated is null)
        {
            var exists = _leaves.Find(l => l.Id == id).FirstOrDefault();
            if (exists is null) return (null, null);
            return (null, $"Leave request is already {exists.Status} and cannot be reviewed again.");
        }

        var employee = _employees.Find(e => e.Id == updated.EmployeeId).FirstOrDefault();
        if (employee is not null && request.Status == LeaveStatus.Approved)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            if (updated.StartDate <= today && updated.EndDate >= today)
            {
                _employees.UpdateOne(
                    e => e.Id == employee.Id,
                    Builders<Employee>.Update.Set(e => e.Status, EmployeeStatus.OnLeave));
            }
        }

        var departments = _departments.Find(FilterDefinition<Department>.Empty)
            .ToList()
            .ToDictionary(d => d.Id, d => d.Name);
        var employees = _employees.Find(FilterDefinition<Employee>.Empty)
            .ToList()
            .ToDictionary(e => e.Id);
        return (MapLeaveViewModel(updated, employees, departments), null);
    }

    public LeaveRequestViewModel? ReviewLeaveRequest(int id, ReviewLeaveRequest request)
    {
        var (leave, _) = ReviewLeaveRequestAtomic(id, request);
        return leave;
    }

    public DashboardSummary GetDashboardSummary()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var departmentList = _departments.Find(FilterDefinition<Department>.Empty)
            .SortBy(d => d.Name)
            .ToList();
        var employeeList = _employees.Find(FilterDefinition<Employee>.Empty).ToList();
        var attendanceList = _attendance.Find(FilterDefinition<AttendanceRecord>.Empty).ToList();
        var leaveList = _leaves.Find(FilterDefinition<LeaveRequest>.Empty).ToList();

        var departments = departmentList.ToDictionary(d => d.Id, d => d.Name);
        var employeesById = employeeList.ToDictionary(e => e.Id);

        return new DashboardSummary
        {
            TotalEmployees = employeeList.Count,
            ActiveEmployees = employeeList.Count(e => e.Status == EmployeeStatus.Active),
            TotalDepartments = departmentList.Count,
            PendingLeaveRequests = leaveList.Count(l => l.Status == LeaveStatus.Pending),
            TodayPresentCount = attendanceList.Count(a =>
                a.Date == today &&
                (a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Remote || a.Status == AttendanceStatus.Late)),
            TotalAnnualPayroll = employeeList.Where(e => e.Status != EmployeeStatus.Inactive).Sum(e => e.Salary),
            DepartmentBreakdown = departmentList
                .Select(d => new DepartmentHeadcountItem
                {
                    DepartmentId = d.Id,
                    DepartmentName = d.Name,
                    Code = d.Code,
                    EmployeeCount = employeeList.Count(e => e.DepartmentId == d.Id),
                    AnnualBudget = d.AnnualBudget
                })
                .ToList(),
            RecentLeaveRequests = leaveList
                .OrderByDescending(l => l.CreatedAtUtc)
                .Take(5)
                .Select(l => MapLeaveViewModel(l, employeesById, departments))
                .ToList(),
            RecentHires = employeeList
                .OrderByDescending(e => e.HireDate)
                .Take(5)
                .Select(e => MapEmployeeViewModel(e, departments))
                .ToList()
        };
    }

    public AppUser? FindUserByEmail(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return _users.Find(u => u.Email == normalized).FirstOrDefault();
    }

    public AppUser? FindUserById(int userId)
    {
        return _users.Find(u => u.Id == userId).FirstOrDefault();
    }

    public Employee? FindEmployeeByEmail(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return _employees.Find(FilterDefinition<Employee>.Empty)
            .ToList()
            .FirstOrDefault(e => e.Email.Equals(normalized, StringComparison.OrdinalIgnoreCase));
    }

    public AppUser CreateUser(string fullName, string email, string passwordHash, UserRole role)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var matchingEmployee = FindEmployeeByEmail(normalizedEmail);

        var user = new AppUser
        {
            Id = GetNextSequence("users"),
            FullName = fullName.Trim(),
            Email = normalizedEmail,
            PasswordHash = passwordHash,
            Role = role,
            IsVerified = false,
            IsActive = true,
            EmployeeId = matchingEmployee?.Id,
            DepartmentId = matchingEmployee?.DepartmentId,
            CreatedAtUtc = DateTime.UtcNow
        };
        _users.InsertOne(user);
        return user;
    }

    public void MarkUserVerified(int userId)
    {
        var update = Builders<AppUser>.Update
            .Set(u => u.IsVerified, true)
            .Set(u => u.LastLoginAtUtc, DateTime.UtcNow)
            .Set(u => u.FailedLoginAttempts, 0)
            .Set(u => u.LockoutUntilUtc, null)
            .Set(u => u.UpdatedAtUtc, DateTime.UtcNow);
        _users.UpdateOne(u => u.Id == userId, update);
    }

    public void RecordFailedLogin(int userId, int maxAttempts = 5, int lockoutMinutes = 15)
    {
        var user = FindUserById(userId);
        if (user is null) return;

        var attempts = user.FailedLoginAttempts + 1;
        DateTime? lockoutUntil = attempts >= maxAttempts
            ? DateTime.UtcNow.AddMinutes(lockoutMinutes)
            : user.LockoutUntilUtc;

        var update = Builders<AppUser>.Update
            .Set(u => u.FailedLoginAttempts, attempts)
            .Set(u => u.LockoutUntilUtc, lockoutUntil)
            .Set(u => u.UpdatedAtUtc, DateTime.UtcNow);
        _users.UpdateOne(u => u.Id == userId, update);
    }

    public void ResetFailedLogins(int userId)
    {
        var update = Builders<AppUser>.Update
            .Set(u => u.FailedLoginAttempts, 0)
            .Set(u => u.LockoutUntilUtc, null)
            .Set(u => u.UpdatedAtUtc, DateTime.UtcNow);
        _users.UpdateOne(u => u.Id == userId, update);
    }

    public List<ManagedUserViewModel> GetManagedUsers()
    {
        return _users.Find(FilterDefinition<AppUser>.Empty)
            .SortBy(u => u.Id)
            .ToList()
            .Select(u => new ManagedUserViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email,
                Role = u.Role,
                IsActive = u.IsActive,
                IsVerified = u.IsVerified,
                EmployeeId = u.EmployeeId,
                DepartmentId = u.DepartmentId,
                CreatedAtUtc = u.CreatedAtUtc,
                LastLoginAtUtc = u.LastLoginAtUtc
            })
            .ToList();
    }

    public ManagedUserViewModel? UpdateUserRole(int userId, UserRole newRole, int? employeeId, int? departmentId)
    {
        var user = FindUserById(userId);
        if (user is null) return null;

        var update = Builders<AppUser>.Update
            .Set(u => u.Role, newRole)
            .Set(u => u.UpdatedAtUtc, DateTime.UtcNow);

        if (employeeId.HasValue) update = update.Set(u => u.EmployeeId, employeeId.Value);
        if (departmentId.HasValue) update = update.Set(u => u.DepartmentId, departmentId.Value);

        var updated = _users.FindOneAndUpdate(
            u => u.Id == userId,
            update,
            new FindOneAndUpdateOptions<AppUser> { ReturnDocument = ReturnDocument.After });

        if (updated is null) return null;

        return new ManagedUserViewModel
        {
            Id = updated.Id,
            FullName = updated.FullName,
            Email = updated.Email,
            Role = updated.Role,
            IsActive = updated.IsActive,
            IsVerified = updated.IsVerified,
            EmployeeId = updated.EmployeeId,
            DepartmentId = updated.DepartmentId,
            CreatedAtUtc = updated.CreatedAtUtc,
            LastLoginAtUtc = updated.LastLoginAtUtc
        };
    }

    public ManagedUserViewModel? UpdateUserStatus(int userId, bool isActive)
    {
        var updated = _users.FindOneAndUpdate(
            u => u.Id == userId,
            Builders<AppUser>.Update
                .Set(u => u.IsActive, isActive)
                .Set(u => u.UpdatedAtUtc, DateTime.UtcNow),
            new FindOneAndUpdateOptions<AppUser> { ReturnDocument = ReturnDocument.After });

        if (updated is null) return null;

        if (!isActive)
        {
            RevokeAllUserRefreshTokens(userId);
        }

        return new ManagedUserViewModel
        {
            Id = updated.Id,
            FullName = updated.FullName,
            Email = updated.Email,
            Role = updated.Role,
            IsActive = updated.IsActive,
            IsVerified = updated.IsVerified,
            EmployeeId = updated.EmployeeId,
            DepartmentId = updated.DepartmentId,
            CreatedAtUtc = updated.CreatedAtUtc,
            LastLoginAtUtc = updated.LastLoginAtUtc
        };
    }

    public void SaveOtp(string email, UserRole role, string otpHash, DateTime expiresAtUtc)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var record = new OtpRecord
        {
            Email = normalized,
            Role = role,
            OtpHash = otpHash,
            AttemptCount = 0,
            ExpiresAtUtc = expiresAtUtc
        };
        _otps.ReplaceOne(o => o.Email == normalized, record, new ReplaceOptions { IsUpsert = true });
    }

    public int IncrementOtpAttempts(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var updated = _otps.FindOneAndUpdate(
            o => o.Email == normalized,
            Builders<OtpRecord>.Update.Inc(o => o.AttemptCount, 1),
            new FindOneAndUpdateOptions<OtpRecord> { ReturnDocument = ReturnDocument.After });
        return updated?.AttemptCount ?? 0;
    }

    public OtpRecord? GetOtp(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return _otps.Find(o => o.Email == normalized).FirstOrDefault();
    }

    public void DeleteOtp(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        _otps.DeleteOne(o => o.Email == normalized);
    }

    public RefreshTokenRecord CreateRefreshToken(int userId, string tokenHash, DateTime expiresAtUtc, string? familyId = null, string? ipAddress = null, string? userAgent = null)
    {
        var record = new RefreshTokenRecord
        {
            Id = GetNextSequence("refresh_tokens"),
            UserId = userId,
            TokenHash = tokenHash,
            FamilyId = string.IsNullOrWhiteSpace(familyId) ? Guid.NewGuid().ToString("N") : familyId,
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = expiresAtUtc,
            CreatedByIp = ipAddress,
            UserAgent = userAgent
        };
        _refreshTokens.InsertOne(record);
        return record;
    }

    public RefreshTokenRecord? GetRefreshTokenByHash(string tokenHash)
    {
        return _refreshTokens.Find(r => r.TokenHash == tokenHash).FirstOrDefault();
    }

    public bool RevokeRefreshToken(string tokenHash, string? replacedByTokenHash = null)
    {
        var filter = Builders<RefreshTokenRecord>.Filter.And(
            Builders<RefreshTokenRecord>.Filter.Eq(r => r.TokenHash, tokenHash),
            Builders<RefreshTokenRecord>.Filter.Eq(r => r.RevokedAtUtc, null));

        var update = Builders<RefreshTokenRecord>.Update
            .Set(r => r.RevokedAtUtc, DateTime.UtcNow)
            .Set(r => r.ReplacedByTokenHash, replacedByTokenHash);

        var result = _refreshTokens.UpdateOne(filter, update);
        return result.ModifiedCount > 0;
    }

    public void RevokeTokenFamily(string familyId)
    {
        var filter = Builders<RefreshTokenRecord>.Filter.And(
            Builders<RefreshTokenRecord>.Filter.Eq(r => r.FamilyId, familyId),
            Builders<RefreshTokenRecord>.Filter.Eq(r => r.RevokedAtUtc, null));

        _refreshTokens.UpdateMany(filter, Builders<RefreshTokenRecord>.Update.Set(r => r.RevokedAtUtc, DateTime.UtcNow));
    }

    public void RevokeAllUserRefreshTokens(int userId)
    {
        var filter = Builders<RefreshTokenRecord>.Filter.And(
            Builders<RefreshTokenRecord>.Filter.Eq(r => r.UserId, userId),
            Builders<RefreshTokenRecord>.Filter.Eq(r => r.RevokedAtUtc, null));

        _refreshTokens.UpdateMany(filter, Builders<RefreshTokenRecord>.Update.Set(r => r.RevokedAtUtc, DateTime.UtcNow));
    }

    public List<RoleDefinition> GetRoles()
    {
        return _roles.Find(FilterDefinition<RoleDefinition>.Empty)
            .SortByDescending(r => r.HierarchyLevel)
            .ToList();
    }

    public RoleDefinition? GetRoleById(int id)
    {
        return _roles.Find(r => r.Id == id).FirstOrDefault();
    }

    public RoleDefinition? GetRoleByCode(string code)
    {
        return _roles.Find(r => r.Code == code).FirstOrDefault();
    }

    public string GetRoleDisplayName(UserRole role)
    {
        return GetRoleByCode(role.ToString())?.Name ?? role.ToString();
    }

    public List<PermissionDefinition> GetPermissions()
    {
        return _permissions.Find(FilterDefinition<PermissionDefinition>.Empty)
            .SortBy(p => p.Module)
            .ThenBy(p => p.Key)
            .ToList();
    }

    public List<string> GetPermissionsForRole(string roleCode)
    {
        if (string.Equals(roleCode, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase))
        {
            return PermissionKeys.All.Select(p => p.Key).ToList();
        }

        var role = _roles.Find(r => r.Code == roleCode).FirstOrDefault();
        return role?.Permissions ?? [];
    }

    public RoleDefinition? UpdateRolePermissions(int roleId, IEnumerable<string> permissionKeys)
    {
        var existing = GetRoleById(roleId);
        if (existing is null) return null;

        var validKeys = PermissionKeys.All.Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var sanitized = permissionKeys
            .Where(k => !string.IsNullOrWhiteSpace(k) && validKeys.Contains(k.Trim()))
            .Select(k => k.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(k => k)
            .ToList();

        return _roles.FindOneAndUpdate(
            r => r.Id == roleId,
            Builders<RoleDefinition>.Update.Set(r => r.Permissions, sanitized),
            new FindOneAndUpdateOptions<RoleDefinition> { ReturnDocument = ReturnDocument.After });
    }

    public void LogAudit(
        int? actorUserId,
        string actorEmail,
        string actorRole,
        string action,
        string module,
        string entityType,
        string? entityId = null,
        object? before = null,
        object? after = null,
        string? ipAddress = null,
        string? userAgent = null,
        string? notes = null)
    {
        var entry = new AuditLog
        {
            Id = GetNextSequence("audit_logs"),
            ActorUserId = actorUserId,
            ActorEmail = string.IsNullOrWhiteSpace(actorEmail) ? "system" : actorEmail,
            ActorRole = string.IsNullOrWhiteSpace(actorRole) ? "system" : actorRole,
            Action = action,
            Module = module,
            EntityType = entityType,
            EntityId = entityId,
            BeforeJson = before is null ? null : JsonSerializer.Serialize(before),
            AfterJson = after is null ? null : JsonSerializer.Serialize(after),
            IpAddress = ipAddress,
            UserAgent = userAgent,
            Notes = notes,
            TimestampUtc = DateTime.UtcNow
        };
        _auditLogs.InsertOne(entry);
    }

    public PagedAuditLogsResult GetAuditLogs(string? module = null, string? action = null, int? actorUserId = null, int page = 1, int pageSize = 30)
    {
        var builder = Builders<AuditLog>.Filter;
        var filters = new List<FilterDefinition<AuditLog>>();

        if (!string.IsNullOrWhiteSpace(module)) filters.Add(builder.Eq(a => a.Module, module.Trim()));
        if (!string.IsNullOrWhiteSpace(action)) filters.Add(builder.Eq(a => a.Action, action.Trim()));
        if (actorUserId.HasValue) filters.Add(builder.Eq(a => a.ActorUserId, actorUserId.Value));

        var combined = filters.Count == 0 ? builder.Empty : builder.And(filters);
        var totalCount = (int)_auditLogs.CountDocuments(combined);
        var safeSize = Math.Clamp(pageSize, 1, 100);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)safeSize));
        var safePage = Math.Clamp(page, 1, totalPages);

        var items = _auditLogs.Find(combined)
            .SortByDescending(a => a.TimestampUtc)
            .ThenByDescending(a => a.Id)
            .Skip((safePage - 1) * safeSize)
            .Limit(safeSize)
            .ToList();

        return new PagedAuditLogsResult
        {
            Items = items,
            TotalCount = totalCount,
            Page = safePage,
            PageSize = safeSize,
            TotalPages = totalPages
        };
    }

    public CompanySettings GetCompanySettings()
    {
        var settings = _companySettings.Find(s => s.Id == 1).FirstOrDefault();
        if (settings is not null) return settings;

        settings = new CompanySettings { Id = 1 };
        _companySettings.InsertOne(settings);
        return settings;
    }

    public CompanySettings UpdateCompanySettings(CompanySettings updated, int actorUserId)
    {
        updated.Id = 1;
        updated.UpdatedAtUtc = DateTime.UtcNow;
        updated.UpdatedByUserId = actorUserId;
        _companySettings.ReplaceOne(s => s.Id == 1, updated, new ReplaceOptions { IsUpsert = true });
        return updated;
    }

    public UserProfileViewModel BuildUserProfile(AppUser user)
    {
        return new UserProfileViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            Role = user.Role,
            RoleDisplayName = GetRoleDisplayName(user.Role),
            EmployeeId = user.EmployeeId,
            DepartmentId = user.DepartmentId,
            IsActive = user.IsActive,
            Permissions = GetPermissionsForRole(user.Role.ToString())
        };
    }

    public HashSet<int>? GetScopedEmployeeIds(int userId, string roleCode)
    {
        if (string.Equals(roleCode, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(roleCode, nameof(UserRole.HR), StringComparison.OrdinalIgnoreCase))
        {
            return null; // Unrestricted company-wide scope
        }

        var user = FindUserById(userId);
        if (user is null) return [];

        if (string.Equals(roleCode, nameof(UserRole.Manager), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(roleCode, nameof(UserRole.TeamLeader), StringComparison.OrdinalIgnoreCase))
        {
            var deptId = user.DepartmentId;
            if (!deptId.HasValue && user.EmployeeId.HasValue)
            {
                deptId = _employees.Find(e => e.Id == user.EmployeeId.Value).FirstOrDefault()?.DepartmentId;
            }
            if (!deptId.HasValue)
            {
                var emp = FindEmployeeByEmail(user.Email);
                deptId = emp?.DepartmentId;
            }

            if (deptId.HasValue)
            {
                return _employees.Find(e => e.DepartmentId == deptId.Value)
                    .Project(e => e.Id)
                    .ToList()
                    .ToHashSet();
            }
        }

        var ownId = user.EmployeeId ?? FindEmployeeByEmail(user.Email)?.Id;
        return ownId.HasValue ? [ownId.Value] : [];
    }

    public int AllocateNextId(string sequenceName) => GetNextSequence(sequenceName);

    public int AllocateIdBlock(string sequenceName, int count)
    {
        if (count <= 0) return 0;
        var filter = Builders<SequenceCounter>.Filter.Eq(c => c.Name, sequenceName);
        var update = Builders<SequenceCounter>.Update.Inc(c => c.Value, count);
        var options = new FindOneAndUpdateOptions<SequenceCounter>
        {
            IsUpsert = true,
            ReturnDocument = ReturnDocument.After
        };
        var counter = _counters.FindOneAndUpdate(filter, update, options);
        return counter.Value - count + 1; // First ID in reserved block
    }

    private int GetNextSequence(string sequenceName)
    {
        var filter = Builders<SequenceCounter>.Filter.Eq(c => c.Name, sequenceName);
        var update = Builders<SequenceCounter>.Update.Inc(c => c.Value, 1);
        var options = new FindOneAndUpdateOptions<SequenceCounter>
        {
            IsUpsert = true,
            ReturnDocument = ReturnDocument.After
        };

        var counter = _counters.FindOneAndUpdate(filter, update, options);
        return counter.Value;
    }

    private void SeedIfEmpty(IWebHostEnvironment env)
    {
        if (_departments.CountDocuments(FilterDefinition<Department>.Empty) > 0)
        {
            return;
        }

        LegacySnapshot? snapshot = null;
        var legacyPath = Path.Combine(env.ContentRootPath, "App_Data", "hr-data.json");
        if (File.Exists(legacyPath))
        {
            try
            {
                var json = File.ReadAllText(legacyPath);
                snapshot = JsonSerializer.Deserialize<LegacySnapshot>(json, new JsonSerializerOptions
                {
                    Converters = { new JsonStringEnumConverter() }
                });
            }
            catch
            {
                snapshot = null;
            }
        }

        snapshot ??= BuildDefaultSeed();

        if (snapshot.Departments.Count > 0) _departments.InsertMany(snapshot.Departments);
        if (snapshot.Employees.Count > 0) _employees.InsertMany(snapshot.Employees);
        if (snapshot.AttendanceRecords.Count > 0) _attendance.InsertMany(snapshot.AttendanceRecords);
        if (snapshot.LeaveRequests.Count > 0) _leaves.InsertMany(snapshot.LeaveRequests);

        SetCounter("departments", snapshot.Departments.Count == 0 ? 0 : snapshot.Departments.Max(d => d.Id));
        SetCounter("employees", snapshot.Employees.Count == 0 ? 0 : snapshot.Employees.Max(e => e.Id));
        SetCounter("attendance_records", snapshot.AttendanceRecords.Count == 0 ? 0 : snapshot.AttendanceRecords.Max(a => a.Id));
        SetCounter("leave_requests", snapshot.LeaveRequests.Count == 0 ? 0 : snapshot.LeaveRequests.Max(l => l.Id));
    }

    private void SetCounter(string name, int value)
    {
        var filter = Builders<SequenceCounter>.Filter.Eq(c => c.Name, name);
        var update = Builders<SequenceCounter>.Update.Set(c => c.Value, value);
        _counters.UpdateOne(filter, update, new UpdateOptions { IsUpsert = true });
    }

    private void EnsureCounterAtLeast(string name, int minValue)
    {
        var existing = _counters.Find(c => c.Name == name).FirstOrDefault();
        if (existing is null || existing.Value < minValue)
        {
            SetCounter(name, minValue);
        }
    }

    private void EnsureCountersSynced()
    {
        var maxDept = _departments.Find(FilterDefinition<Department>.Empty).SortByDescending(d => d.Id).Limit(1).FirstOrDefault()?.Id ?? 0;
        var maxEmp = _employees.Find(FilterDefinition<Employee>.Empty).SortByDescending(e => e.Id).Limit(1).FirstOrDefault()?.Id ?? 0;
        var maxAtt = _attendance.Find(FilterDefinition<AttendanceRecord>.Empty).SortByDescending(a => a.Id).Limit(1).FirstOrDefault()?.Id ?? 0;
        var maxLeave = _leaves.Find(FilterDefinition<LeaveRequest>.Empty).SortByDescending(l => l.Id).Limit(1).FirstOrDefault()?.Id ?? 0;
        var maxUser = _users.Find(FilterDefinition<AppUser>.Empty).SortByDescending(u => u.Id).Limit(1).FirstOrDefault()?.Id ?? 0;
        var maxRefresh = _refreshTokens.Find(FilterDefinition<RefreshTokenRecord>.Empty).SortByDescending(r => r.Id).Limit(1).FirstOrDefault()?.Id ?? 0;
        var maxAudit = _auditLogs.Find(FilterDefinition<AuditLog>.Empty).SortByDescending(a => a.Id).Limit(1).FirstOrDefault()?.Id ?? 0;
        var maxRole = _roles.Find(FilterDefinition<RoleDefinition>.Empty).SortByDescending(r => r.Id).Limit(1).FirstOrDefault()?.Id ?? 0;
        var maxPerm = _permissions.Find(FilterDefinition<PermissionDefinition>.Empty).SortByDescending(p => p.Id).Limit(1).FirstOrDefault()?.Id ?? 0;
        var maxDesig = _designations.Find(FilterDefinition<Designation>.Empty).SortByDescending(d => d.Id).Limit(1).FirstOrDefault()?.Id ?? 0;
        var maxEmpHist = _employeeHistory.Find(FilterDefinition<EmployeeHistoryEntry>.Empty).SortByDescending(h => h.Id).Limit(1).FirstOrDefault()?.Id ?? 0;

        EnsureCounterAtLeast("departments", maxDept);
        EnsureCounterAtLeast("employees", maxEmp);
        EnsureCounterAtLeast("attendance_records", maxAtt);
        EnsureCounterAtLeast("leave_requests", maxLeave);
        EnsureCounterAtLeast("users", maxUser);
        EnsureCounterAtLeast("refresh_tokens", maxRefresh);
        EnsureCounterAtLeast("audit_logs", maxAudit);
        EnsureCounterAtLeast("roles", maxRole);
        EnsureCounterAtLeast("permissions", maxPerm);
        EnsureCounterAtLeast("designations", maxDesig);
        EnsureCounterAtLeast("employee_history", maxEmpHist);
    }

    private void SeedRbacAndCompanySettings()
    {
        // Seed permissions catalog idempotently
        var existingPermKeys = _permissions.Find(FilterDefinition<PermissionDefinition>.Empty)
            .Project(p => p.Key)
            .ToList()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, module, description) in PermissionKeys.All)
        {
            if (existingPermKeys.Contains(key)) continue;
            _permissions.InsertOne(new PermissionDefinition
            {
                Id = GetNextSequence("permissions"),
                Key = key,
                Module = module,
                Description = description
            });
        }

        // Seed 5 system roles idempotently
        var defaultRoles = new List<(UserRole Role, string Name, string Description, int Level, string[] Perms)>
        {
            (UserRole.SuperAdmin, "Super Admin", "Full platform-level administrative access.", 100,
                PermissionKeys.All.Select(p => p.Key).ToArray()),
            (UserRole.HR, "Admin / HR", "Company-level HR, people operations, settings, and payroll management.", 80,
                [
                    PermissionKeys.EmployeeView, PermissionKeys.EmployeeViewAll, PermissionKeys.EmployeeCreate,
                    PermissionKeys.EmployeeUpdate, PermissionKeys.EmployeeArchive, PermissionKeys.EmployeeSalaryView,
                    PermissionKeys.DepartmentView, PermissionKeys.DepartmentManage,
                    PermissionKeys.AttendanceView, PermissionKeys.AttendanceViewAll, PermissionKeys.AttendanceManage, PermissionKeys.AttendanceApprove,
                    PermissionKeys.LeaveApply, PermissionKeys.LeaveView, PermissionKeys.LeaveViewAll, PermissionKeys.LeaveApprove,
                    PermissionKeys.PayrollView, PermissionKeys.PayrollManage, PermissionKeys.PayrollApprove,
                    PermissionKeys.PerformanceView, PermissionKeys.PerformanceManage,
                    PermissionKeys.RecruitmentManage, PermissionKeys.TrainingManage, PermissionKeys.AssetManage,
                    PermissionKeys.ExpenseApprove, PermissionKeys.DocumentManage,
                    PermissionKeys.SettingsView, PermissionKeys.SettingsManage,
                    PermissionKeys.AuditView, PermissionKeys.RoleView, PermissionKeys.UserManage
                ]),
            (UserRole.Manager, "Manager", "Department-level manager with team oversight and approval authority.", 60,
                [
                    PermissionKeys.EmployeeView, PermissionKeys.DepartmentView,
                    PermissionKeys.AttendanceView, PermissionKeys.AttendanceApprove,
                    PermissionKeys.LeaveApply, PermissionKeys.LeaveView, PermissionKeys.LeaveApprove,
                    PermissionKeys.PerformanceView, PermissionKeys.PerformanceManage,
                    PermissionKeys.ExpenseApprove, PermissionKeys.SettingsView
                ]),
            (UserRole.TeamLeader, "Team Leader", "Team lead with scoped team visibility and first-level approval rights.", 40,
                [
                    PermissionKeys.EmployeeView,
                    PermissionKeys.AttendanceView, PermissionKeys.AttendanceApprove,
                    PermissionKeys.LeaveApply, PermissionKeys.LeaveView, PermissionKeys.LeaveApprove,
                    PermissionKeys.PerformanceView
                ]),
            (UserRole.Employee, "Employee", "Standard employee self-service access to personal records.", 10,
                [
                    PermissionKeys.EmployeeView,
                    PermissionKeys.AttendanceView,
                    PermissionKeys.LeaveApply, PermissionKeys.LeaveView,
                    PermissionKeys.PerformanceView
                ])
        };

        foreach (var (role, name, description, level, perms) in defaultRoles)
        {
            var code = role.ToString();
            var existing = _roles.Find(r => r.Code == code).FirstOrDefault();
            var extraPerms = new List<string>();
            if (role is UserRole.SuperAdmin or UserRole.HR)
            {
                extraPerms.AddRange([
                    PermissionKeys.OnboardingView, PermissionKeys.OnboardingManage,
                    PermissionKeys.OffboardingView, PermissionKeys.OffboardingManage,
                    PermissionKeys.OffboardingApprove, PermissionKeys.OffboardingClearance,
                    PermissionKeys.HelpdeskView, PermissionKeys.HelpdeskCreate,
                    PermissionKeys.HelpdeskManage, PermissionKeys.HelpdeskAssign,
                    PermissionKeys.HelpdeskInternalNote
                ]);
            }
            else if (role == UserRole.Manager)
            {
                extraPerms.AddRange([
                    PermissionKeys.OnboardingView,
                    PermissionKeys.OffboardingView, PermissionKeys.OffboardingApprove,
                    PermissionKeys.HelpdeskView, PermissionKeys.HelpdeskCreate
                ]);
            }
            else
            {
                extraPerms.AddRange([
                    PermissionKeys.OnboardingView, PermissionKeys.OffboardingView,
                    PermissionKeys.HelpdeskView, PermissionKeys.HelpdeskCreate
                ]);
            }

            if (existing is not null)
            {
                // Idempotently grant newly introduced onboarding/offboarding permissions to existing system roles.
                var toAdd = extraPerms
                    .Where(p => !existing.Permissions.Contains(p, StringComparer.OrdinalIgnoreCase))
                    .ToList();

                if (toAdd.Count > 0)
                {
                    _roles.UpdateOne(
                        r => r.Id == existing.Id,
                        Builders<RoleDefinition>.Update.AddToSetEach(r => r.Permissions, toAdd));
                }
                continue;
            }

            var seedPerms = perms.ToList();
            foreach (var p in extraPerms)
            {
                if (!seedPerms.Contains(p, StringComparer.OrdinalIgnoreCase))
                    seedPerms.Add(p);
            }

            _roles.InsertOne(new RoleDefinition
            {
                Id = GetNextSequence("roles"),
                Code = code,
                Name = name,
                Description = description,
                HierarchyLevel = level,
                IsSystem = true,
                Permissions = seedPerms
            });
        }

        // Seed single-company default settings (Id = 1)
        if (_companySettings.CountDocuments(s => s.Id == 1) == 0)
        {
            _companySettings.InsertOne(new CompanySettings { Id = 1 });
        }

        // Backfill IsActive = true on legacy user documents missing the field
        var legacyFilter = Builders<AppUser>.Filter.Exists("IsActive", false);
        _users.UpdateMany(legacyFilter, Builders<AppUser>.Update.Set(u => u.IsActive, true));
    }

    private void EnsureIndexes()
    {
        TryCreateIndex(() => _users.Indexes.CreateOne(
            new CreateIndexModel<AppUser>(
                Builders<AppUser>.IndexKeys.Ascending(u => u.Email),
                new CreateIndexOptions { Unique = true, Name = "ux_users_email" })));

        TryCreateIndex(() => _employees.Indexes.CreateOne(
            new CreateIndexModel<Employee>(
                Builders<Employee>.IndexKeys.Ascending(e => e.Email),
                new CreateIndexOptions { Unique = true, Name = "ux_employees_email" })));

        TryCreateIndex(() => _employees.Indexes.CreateOne(
            new CreateIndexModel<Employee>(
                Builders<Employee>.IndexKeys.Ascending(e => e.EmployeeCode),
                new CreateIndexOptions { Unique = true, Name = "ux_employees_code" })));

        TryCreateIndex(() => _employees.Indexes.CreateOne(
            new CreateIndexModel<Employee>(
                Builders<Employee>.IndexKeys.Ascending(e => e.DepartmentId).Ascending(e => e.Status),
                new CreateIndexOptions { Name = "ix_employees_dept_status" })));

        TryCreateIndex(() => _departments.Indexes.CreateOne(
            new CreateIndexModel<Department>(
                Builders<Department>.IndexKeys.Ascending(d => d.Code),
                new CreateIndexOptions { Unique = true, Name = "ux_departments_code" })));

        TryCreateIndex(() => _attendance.Indexes.CreateOne(
            new CreateIndexModel<AttendanceRecord>(
                Builders<AttendanceRecord>.IndexKeys.Ascending(a => a.EmployeeId).Ascending(a => a.Date),
                new CreateIndexOptions { Unique = true, Name = "ux_attendance_emp_date" })));

        TryCreateIndex(() => _leaves.Indexes.CreateOne(
            new CreateIndexModel<LeaveRequest>(
                Builders<LeaveRequest>.IndexKeys.Ascending(l => l.EmployeeId).Ascending(l => l.Status).Descending(l => l.CreatedAtUtc),
                new CreateIndexOptions { Name = "ix_leaves_emp_status_created" })));

        TryCreateIndex(() => _otps.Indexes.CreateOne(
            new CreateIndexModel<OtpRecord>(
                Builders<OtpRecord>.IndexKeys.Ascending(o => o.ExpiresAtUtc),
                new CreateIndexOptions { ExpireAfter = TimeSpan.Zero, Name = "ttl_otps_expires" })));

        TryCreateIndex(() => _refreshTokens.Indexes.CreateOne(
            new CreateIndexModel<RefreshTokenRecord>(
                Builders<RefreshTokenRecord>.IndexKeys.Ascending(r => r.TokenHash),
                new CreateIndexOptions { Unique = true, Name = "ux_refresh_token_hash" })));

        TryCreateIndex(() => _refreshTokens.Indexes.CreateOne(
            new CreateIndexModel<RefreshTokenRecord>(
                Builders<RefreshTokenRecord>.IndexKeys.Ascending(r => r.UserId).Ascending(r => r.FamilyId),
                new CreateIndexOptions { Name = "ix_refresh_user_family" })));

        TryCreateIndex(() => _refreshTokens.Indexes.CreateOne(
            new CreateIndexModel<RefreshTokenRecord>(
                Builders<RefreshTokenRecord>.IndexKeys.Ascending(r => r.ExpiresAtUtc),
                new CreateIndexOptions { ExpireAfter = TimeSpan.Zero, Name = "ttl_refresh_expires" })));

        TryCreateIndex(() => _roles.Indexes.CreateOne(
            new CreateIndexModel<RoleDefinition>(
                Builders<RoleDefinition>.IndexKeys.Ascending(r => r.Code),
                new CreateIndexOptions { Unique = true, Name = "ux_roles_code" })));

        TryCreateIndex(() => _permissions.Indexes.CreateOne(
            new CreateIndexModel<PermissionDefinition>(
                Builders<PermissionDefinition>.IndexKeys.Ascending(p => p.Key),
                new CreateIndexOptions { Unique = true, Name = "ux_permissions_key" })));

        TryCreateIndex(() => _auditLogs.Indexes.CreateOne(
            new CreateIndexModel<AuditLog>(
                Builders<AuditLog>.IndexKeys.Descending(a => a.TimestampUtc),
                new CreateIndexOptions { Name = "ix_audit_timestamp" })));

        TryCreateIndex(() => _auditLogs.Indexes.CreateOne(
            new CreateIndexModel<AuditLog>(
                Builders<AuditLog>.IndexKeys.Ascending(a => a.Module).Ascending(a => a.Action),
                new CreateIndexOptions { Name = "ix_audit_module_action" })));

        TryCreateIndex(() => _designations.Indexes.CreateOne(
            new CreateIndexModel<Designation>(
                Builders<Designation>.IndexKeys.Ascending(d => d.Code),
                new CreateIndexOptions { Unique = true, Name = "ux_designations_code" })));

        TryCreateIndex(() => _employeeHistory.Indexes.CreateOne(
            new CreateIndexModel<EmployeeHistoryEntry>(
                Builders<EmployeeHistoryEntry>.IndexKeys.Ascending(h => h.EmployeeId).Descending(h => h.TimestampUtc),
                new CreateIndexOptions { Name = "ix_emp_history_emp_ts" })));

        TryCreateIndex(() => _employees.Indexes.CreateOne(
            new CreateIndexModel<Employee>(
                Builders<Employee>.IndexKeys.Ascending(e => e.ManagerId),
                new CreateIndexOptions { Name = "ix_employees_manager" })));

        TryCreateIndex(() => _employees.Indexes.CreateOne(
            new CreateIndexModel<Employee>(
                Builders<Employee>.IndexKeys.Ascending(e => e.TeamLeaderId),
                new CreateIndexOptions { Name = "ix_employees_tl" })));

        TryCreateIndex(() => _employees.Indexes.CreateOne(
            new CreateIndexModel<Employee>(
                Builders<Employee>.IndexKeys.Ascending(e => e.DesignationId),
                new CreateIndexOptions { Name = "ix_employees_designation" })));
    }

    private void SeedDesignationsIfEmpty()
    {
        if (_designations.CountDocuments(FilterDefinition<Designation>.Empty) > 0) return;

        var depts = _departments.Find(FilterDefinition<Department>.Empty).ToList();
        int? DeptIdByCode(string code) => depts.FirstOrDefault(d => d.Code.Equals(code, StringComparison.OrdinalIgnoreCase))?.Id;

        var seed = new[]
        {
            new Designation { Id = GetNextSequence("designations"), Title = "VP of Engineering", Code = "VP-ENG", DepartmentId = DeptIdByCode("ENG"), Level = 10, Description = "Executive engineering leadership." },
            new Designation { Id = GetNextSequence("designations"), Title = "Senior Full-Stack Engineer", Code = "SR-SWE", DepartmentId = DeptIdByCode("ENG"), Level = 6, Description = "Senior software development and architecture." },
            new Designation { Id = GetNextSequence("designations"), Title = "Software Engineer", Code = "SWE", DepartmentId = DeptIdByCode("ENG"), Level = 4, Description = "Full-stack product engineering." },
            new Designation { Id = GetNextSequence("designations"), Title = "Head of People Operations", Code = "HEAD-HR", DepartmentId = DeptIdByCode("HR"), Level = 9, Description = "HR strategy, talent, and compliance." },
            new Designation { Id = GetNextSequence("designations"), Title = "HR Specialist", Code = "HR-SPEC", DepartmentId = DeptIdByCode("HR"), Level = 4, Description = "Recruiting, onboarding, and employee relations." },
            new Designation { Id = GetNextSequence("designations"), Title = "Lead Product Designer", Code = "LEAD-DES", DepartmentId = DeptIdByCode("PRD"), Level = 7, Description = "Product design and UX leadership." },
            new Designation { Id = GetNextSequence("designations"), Title = "Finance Controller", Code = "FIN-CTRL", DepartmentId = DeptIdByCode("FIN"), Level = 8, Description = "Financial reporting, payroll, and governance." },
            new Designation { Id = GetNextSequence("designations"), Title = "Account Executive", Code = "AE-SLS", DepartmentId = DeptIdByCode("SLS"), Level = 5, Description = "Enterprise sales and partnerships." }
        };

        _designations.InsertMany(seed);
    }

    public List<DesignationViewModel> GetDesignations(int? departmentId = null)
    {
        var filter = departmentId.HasValue
            ? Builders<Designation>.Filter.Eq(d => d.DepartmentId, departmentId.Value)
            : FilterDefinition<Designation>.Empty;

        var departments = _departments.Find(FilterDefinition<Department>.Empty).ToList().ToDictionary(d => d.Id, d => d.Name);
        var employees = _employees.Find(FilterDefinition<Employee>.Empty).ToList();

        return _designations.Find(filter)
            .SortByDescending(d => d.Level)
            .ThenBy(d => d.Title)
            .ToList()
            .Select(d => new DesignationViewModel
            {
                Id = d.Id,
                Title = d.Title,
                Code = d.Code,
                DepartmentId = d.DepartmentId,
                DepartmentName = d.DepartmentId.HasValue && departments.TryGetValue(d.DepartmentId.Value, out var dn) ? dn : null,
                Level = d.Level,
                Description = d.Description,
                IsActive = d.IsActive,
                EmployeeCount = employees.Count(e => e.DesignationId == d.Id)
            })
            .ToList();
    }

    public DesignationViewModel? GetDesignationById(int id)
    {
        var d = _designations.Find(x => x.Id == id).FirstOrDefault();
        if (d is null) return null;

        string? deptName = d.DepartmentId.HasValue
            ? _departments.Find(x => x.Id == d.DepartmentId.Value).FirstOrDefault()?.Name
            : null;
        return new DesignationViewModel
        {
            Id = d.Id,
            Title = d.Title,
            Code = d.Code,
            DepartmentId = d.DepartmentId,
            DepartmentName = deptName,
            Level = d.Level,
            Description = d.Description,
            IsActive = d.IsActive,
            EmployeeCount = (int)_employees.CountDocuments(e => e.DesignationId == d.Id)
        };
    }

    public (DesignationViewModel? Designation, string? Error) CreateDesignation(DesignationRequest request)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (_designations.CountDocuments(d => d.Code == code) > 0)
        {
            return (null, $"Designation code '{code}' already exists.");
        }
        if (request.DepartmentId.HasValue && _departments.CountDocuments(d => d.Id == request.DepartmentId.Value) == 0)
        {
            return (null, "Selected department does not exist.");
        }

        var desig = new Designation
        {
            Id = GetNextSequence("designations"),
            Title = request.Title.Trim(),
            Code = code,
            DepartmentId = request.DepartmentId,
            Level = request.Level,
            Description = request.Description.Trim(),
            IsActive = request.IsActive
        };
        _designations.InsertOne(desig);
        return (GetDesignationById(desig.Id), null);
    }

    public (DesignationViewModel? Designation, string? Error) UpdateDesignation(int id, DesignationRequest request)
    {
        var existing = _designations.Find(d => d.Id == id).FirstOrDefault();
        if (existing is null) return (null, null);

        var code = request.Code.Trim().ToUpperInvariant();
        if (_designations.CountDocuments(d => d.Id != id && d.Code == code) > 0)
        {
            return (null, $"Designation code '{code}' is already in use.");
        }
        if (request.DepartmentId.HasValue && _departments.CountDocuments(d => d.Id == request.DepartmentId.Value) == 0)
        {
            return (null, "Selected department does not exist.");
        }

        existing.Title = request.Title.Trim();
        existing.Code = code;
        existing.DepartmentId = request.DepartmentId;
        existing.Level = request.Level;
        existing.Description = request.Description.Trim();
        existing.IsActive = request.IsActive;
        _designations.ReplaceOne(d => d.Id == id, existing);
        return (GetDesignationById(id), null);
    }

    public (bool Deleted, string? Error) DeleteDesignation(int id)
    {
        if (_employees.CountDocuments(e => e.DesignationId == id) > 0)
        {
            return (false, "Cannot delete a designation still assigned to employees.");
        }
        var result = _designations.DeleteOne(d => d.Id == id);
        return (result.DeletedCount > 0, null);
    }

    public void RecordEmployeeHistory(
        int employeeId,
        string eventType,
        string summary,
        int? actorUserId,
        string actorEmail,
        object? before = null,
        object? after = null)
    {
        _employeeHistory.InsertOne(new EmployeeHistoryEntry
        {
            Id = GetNextSequence("employee_history"),
            EmployeeId = employeeId,
            EventType = eventType,
            Summary = summary,
            BeforeJson = before is null ? null : JsonSerializer.Serialize(before),
            AfterJson = after is null ? null : JsonSerializer.Serialize(after),
            ActorUserId = actorUserId,
            ActorEmail = string.IsNullOrWhiteSpace(actorEmail) ? "system" : actorEmail,
            TimestampUtc = DateTime.UtcNow
        });
    }

    public List<EmployeeHistoryEntry> GetEmployeeHistory(int employeeId)
    {
        return _employeeHistory.Find(h => h.EmployeeId == employeeId)
            .SortByDescending(h => h.TimestampUtc)
            .ThenByDescending(h => h.Id)
            .ToList();
    }

    public (EmployeeViewModel? Employee, string? Error) TransitionEmployeeLifecycle(
        int id,
        EmployeeLifecycleRequest request,
        int? actorUserId,
        string actorEmail)
    {
        var existing = _employees.Find(e => e.Id == id).FirstOrDefault();
        if (existing is null) return (null, null);

        var effDate = request.EffectiveDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var before = new
        {
            Status = existing.Status.ToString(),
            existing.ConfirmationDate,
            existing.ResignationDate,
            existing.TerminationDate,
            existing.ExitReason
        };

        string summary;
        switch (request.Action)
        {
            case LifecycleAction.Confirm:
                existing.Status = EmployeeStatus.Active;
                existing.ConfirmationDate = effDate;
                summary = $"Employee confirmed effective {effDate:yyyy-MM-dd}.";
                break;
            case LifecycleAction.Resign:
                existing.Status = EmployeeStatus.Resigned;
                existing.ResignationDate = effDate;
                existing.ExitReason = request.Reason?.Trim();
                summary = $"Employee marked as Resigned effective {effDate:yyyy-MM-dd}.";
                break;
            case LifecycleAction.Terminate:
                existing.Status = EmployeeStatus.Terminated;
                existing.TerminationDate = effDate;
                existing.ExitReason = request.Reason?.Trim();
                summary = $"Employee terminated effective {effDate:yyyy-MM-dd}.";
                break;
            case LifecycleAction.Activate:
                existing.Status = EmployeeStatus.Active;
                summary = $"Employee reactivated effective {effDate:yyyy-MM-dd}.";
                break;
            case LifecycleAction.Deactivate:
                existing.Status = EmployeeStatus.Inactive;
                existing.ExitReason = request.Reason?.Trim();
                summary = $"Employee deactivated effective {effDate:yyyy-MM-dd}.";
                break;
            default:
                return (null, "Unsupported lifecycle action.");
        }

        _employees.ReplaceOne(e => e.Id == id, existing);

        var after = new
        {
            Status = existing.Status.ToString(),
            existing.ConfirmationDate,
            existing.ResignationDate,
            existing.TerminationDate,
            existing.ExitReason
        };
        RecordEmployeeHistory(id, $"lifecycle.{request.Action.ToString().ToLowerInvariant()}", summary, actorUserId, actorEmail, before, after);

        return (GetEmployeeById(id), null);
    }

    public EmployeeViewModel? EnrichEmployee(EmployeeViewModel vm)
    {
        if (vm.DesignationId.HasValue)
        {
            vm.DesignationTitle = _designations.Find(d => d.Id == vm.DesignationId.Value).FirstOrDefault()?.Title;
        }
        if (vm.ManagerId.HasValue)
        {
            var mgr = _employees.Find(e => e.Id == vm.ManagerId.Value).FirstOrDefault();
            vm.ManagerName = mgr is null ? null : $"{mgr.FirstName} {mgr.LastName}".Trim();
        }
        if (vm.TeamLeaderId.HasValue)
        {
            var tl = _employees.Find(e => e.Id == vm.TeamLeaderId.Value).FirstOrDefault();
            vm.TeamLeaderName = tl is null ? null : $"{tl.FirstName} {tl.LastName}".Trim();
        }
        vm.DirectReportsCount = (int)_employees.CountDocuments(e => e.ManagerId == vm.Id || e.TeamLeaderId == vm.Id);
        return vm;
    }

    private static void TryCreateIndex(Action createAction)
    {
        try
        {
            createAction();
        }
        catch
        {
            // Avoid blocking startup if legacy duplicate data exists; unique index will be applied once cleaned.
        }
    }

    private static EmployeeViewModel MapEmployeeViewModel(Employee e, IReadOnlyDictionary<int, string> departments)
    {
        return new EmployeeViewModel
        {
            Id = e.Id,
            EmployeeCode = e.EmployeeCode,
            FirstName = e.FirstName,
            LastName = e.LastName,
            Email = e.Email,
            PersonalEmail = e.PersonalEmail,
            Phone = e.Phone,
            DateOfBirth = e.DateOfBirth,
            Gender = e.Gender,
            ProfileImageUrl = e.ProfileImageUrl,
            Address = e.Address ?? new EmployeeAddress(),
            EmergencyContacts = e.EmergencyContacts ?? [],
            JobTitle = e.JobTitle,
            DepartmentId = e.DepartmentId,
            DepartmentName = departments.TryGetValue(e.DepartmentId, out var name) ? name : "Unassigned",
            DesignationId = e.DesignationId,
            TeamName = e.TeamName,
            Branch = string.IsNullOrWhiteSpace(e.Branch) ? e.Location : e.Branch,
            ManagerId = e.ManagerId,
            TeamLeaderId = e.TeamLeaderId,
            EmploymentType = e.EmploymentType,
            Location = e.Location,
            Country = string.IsNullOrWhiteSpace(e.Country) ? "United States" : e.Country,
            PayrollCurrency = string.IsNullOrWhiteSpace(e.PayrollCurrency) ? "USD" : e.PayrollCurrency,
            HireDate = e.HireDate,
            ProbationEndDate = e.ProbationEndDate,
            ConfirmationDate = e.ConfirmationDate,
            ResignationDate = e.ResignationDate,
            TerminationDate = e.TerminationDate,
            ExitReason = e.ExitReason,
            Salary = e.Salary,
            Status = e.Status
        };
    }

    private static LeaveRequestViewModel MapLeaveViewModel(
        LeaveRequest l,
        IReadOnlyDictionary<int, Employee> employees,
        IReadOnlyDictionary<int, string> departments)
    {
        employees.TryGetValue(l.EmployeeId, out var emp);
        var deptName = emp is not null && departments.TryGetValue(emp.DepartmentId, out var name) ? name : "Unassigned";

        return new LeaveRequestViewModel
        {
            Id = l.Id,
            EmployeeId = l.EmployeeId,
            LeaveType = l.LeaveType,
            LeaveTypeId = l.LeaveTypeId,
            IsHalfDay = l.IsHalfDay,
            HalfDaySession = l.HalfDaySession,
            CalculatedDays = l.CalculatedDays,
            SupportingDocumentUrl = l.SupportingDocumentUrl,
            ApprovalInstanceId = l.ApprovalInstanceId,
            CancelledAtUtc = l.CancelledAtUtc,
            StartDate = l.StartDate,
            EndDate = l.EndDate,
            Reason = l.Reason,
            Status = l.Status,
            ReviewedBy = l.ReviewedBy,
            ReviewerNote = l.ReviewerNote,
            CreatedAtUtc = l.CreatedAtUtc,
            EmployeeName = emp is null ? "Unknown Employee" : $"{emp.FirstName} {emp.LastName}",
            DepartmentName = deptName
        };
    }

    private static LegacySnapshot BuildDefaultSeed()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);

        return new LegacySnapshot
        {
            Departments =
            [
                new Department { Id = 1, Name = "Engineering", Code = "ENG", Description = "Platform architecture, product engineering, and QA.", ManagerName = "Aarav Patel", AnnualBudget = 1250000 },
                new Department { Id = 2, Name = "People Operations", Code = "HR", Description = "Talent acquisition, employee relations, and payroll.", ManagerName = "Maya Nair", AnnualBudget = 420000 },
                new Department { Id = 3, Name = "Product & Design", Code = "PRD", Description = "Product strategy, UX research, and interface design.", ManagerName = "Liam Chen", AnnualBudget = 680000 },
                new Department { Id = 4, Name = "Finance & Legal", Code = "FIN", Description = "Accounting, compliance, and corporate governance.", ManagerName = "Sofia Rossi", AnnualBudget = 510000 },
                new Department { Id = 5, Name = "Sales & Growth", Code = "SLS", Description = "Enterprise sales, partnerships, and customer success.", ManagerName = "Noah Brooks", AnnualBudget = 790000 }
            ],
            Employees =
            [
                new Employee { Id = 1, EmployeeCode = "EMP-0001", FirstName = "Aarav", LastName = "Patel", Email = "aarav.patel@company.io", Phone = "+1 (555) 204-8810", JobTitle = "VP of Engineering", DepartmentId = 1, Location = "San Francisco", HireDate = today.AddDays(-820), Salary = 175000, Status = EmployeeStatus.Active },
                new Employee { Id = 2, EmployeeCode = "EMP-0002", FirstName = "Maya", LastName = "Nair", Email = "maya.nair@company.io", Phone = "+1 (555) 204-8811", JobTitle = "Head of People Operations", DepartmentId = 2, Location = "New York", HireDate = today.AddDays(-640), Salary = 132000, Status = EmployeeStatus.Active },
                new Employee { Id = 3, EmployeeCode = "EMP-0003", FirstName = "Liam", LastName = "Chen", Email = "liam.chen@company.io", Phone = "+1 (555) 204-8812", JobTitle = "Lead Product Designer", DepartmentId = 3, Location = "Remote", HireDate = today.AddDays(-490), Salary = 142000, Status = EmployeeStatus.Active },
                new Employee { Id = 4, EmployeeCode = "EMP-0004", FirstName = "Sofia", LastName = "Rossi", Email = "sofia.rossi@company.io", Phone = "+1 (555) 204-8813", JobTitle = "Finance Controller", DepartmentId = 4, Location = "Chicago", HireDate = today.AddDays(-375), Salary = 128000, Status = EmployeeStatus.Active },
                new Employee { Id = 5, EmployeeCode = "EMP-0005", FirstName = "Noah", LastName = "Brooks", Email = "noah.brooks@company.io", Phone = "+1 (555) 204-8814", JobTitle = "Account Executive", DepartmentId = 5, Location = "Austin", HireDate = today.AddDays(-210), Salary = 115000, Status = EmployeeStatus.OnLeave },
                new Employee { Id = 6, EmployeeCode = "EMP-0006", FirstName = "Elena", LastName = "Kovacs", Email = "elena.kovacs@company.io", Phone = "+1 (555) 204-8815", JobTitle = "Senior Full-Stack Engineer", DepartmentId = 1, Location = "Remote", HireDate = today.AddDays(-45), Salary = 148000, Status = EmployeeStatus.Probation }
            ],
            AttendanceRecords =
            [
                new AttendanceRecord { Id = 1, EmployeeId = 1, Date = today, CheckInTime = "08:55", CheckOutTime = "17:30", Status = AttendanceStatus.Present, Notes = "On site" },
                new AttendanceRecord { Id = 2, EmployeeId = 2, Date = today, CheckInTime = "09:02", CheckOutTime = "17:45", Status = AttendanceStatus.Present, Notes = "HR onboarding review" },
                new AttendanceRecord { Id = 3, EmployeeId = 3, Date = today, CheckInTime = "09:10", CheckOutTime = null, Status = AttendanceStatus.Remote, Notes = "Design sprint" },
                new AttendanceRecord { Id = 4, EmployeeId = 4, Date = today, CheckInTime = "09:28", CheckOutTime = null, Status = AttendanceStatus.Late, Notes = "Transit delay" },
                new AttendanceRecord { Id = 5, EmployeeId = 6, Date = today, CheckInTime = "08:50", CheckOutTime = null, Status = AttendanceStatus.Remote, Notes = "Sprint pairing" }
            ],
            LeaveRequests =
            [
                new LeaveRequest { Id = 1, EmployeeId = 5, LeaveType = LeaveType.Annual, StartDate = today.AddDays(-1), EndDate = today.AddDays(3), Reason = "Family vacation", Status = LeaveStatus.Approved, ReviewedBy = "Maya Nair", ReviewerNote = "Enjoy your trip!", CreatedAtUtc = DateTime.UtcNow.AddDays(-4) },
                new LeaveRequest { Id = 2, EmployeeId = 3, LeaveType = LeaveType.Personal, StartDate = today.AddDays(5), EndDate = today.AddDays(6), Reason = "Moving to new apartment", Status = LeaveStatus.Pending, CreatedAtUtc = DateTime.UtcNow.AddHours(-18) },
                new LeaveRequest { Id = 3, EmployeeId = 6, LeaveType = LeaveType.Sick, StartDate = today.AddDays(2), EndDate = today.AddDays(2), Reason = "Dental appointment", Status = LeaveStatus.Pending, CreatedAtUtc = DateTime.UtcNow.AddHours(-6) }
            ]
        };
    }
}
