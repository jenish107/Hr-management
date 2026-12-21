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

        SeedIfEmpty(env);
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
        return MapEmployeeViewModel(employee, departments);
    }

    public (EmployeeViewModel? Employee, string? Error) CreateEmployee(EmployeeRequest request)
    {
        if (_departments.CountDocuments(d => d.Id == request.DepartmentId) == 0)
        {
            return (null, "Selected department does not exist.");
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
            Phone = request.Phone.Trim(),
            JobTitle = request.JobTitle.Trim(),
            DepartmentId = request.DepartmentId,
            Location = string.IsNullOrWhiteSpace(request.Location) ? "Headquarters" : request.Location.Trim(),
            HireDate = request.HireDate,
            Salary = request.Salary,
            Status = request.Status
        };

        _employees.InsertOne(employee);

        var departments = _departments.Find(FilterDefinition<Department>.Empty)
            .ToList()
            .ToDictionary(d => d.Id, d => d.Name);
        return (MapEmployeeViewModel(employee, departments), null);
    }

    public (EmployeeViewModel? Employee, string? Error) UpdateEmployee(int id, EmployeeRequest request)
    {
        var existing = _employees.Find(e => e.Id == id).FirstOrDefault();
        if (existing is null) return (null, null);

        if (_departments.CountDocuments(d => d.Id == request.DepartmentId) == 0)
        {
            return (null, "Selected department does not exist.");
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
        existing.Phone = request.Phone.Trim();
        existing.JobTitle = request.JobTitle.Trim();
        existing.DepartmentId = request.DepartmentId;
        existing.Location = string.IsNullOrWhiteSpace(request.Location) ? "Headquarters" : request.Location.Trim();
        existing.HireDate = request.HireDate;
        existing.Salary = request.Salary;
        existing.Status = request.Status;

        _employees.ReplaceOne(e => e.Id == id, existing);

        var departments = _departments.Find(FilterDefinition<Department>.Empty)
            .ToList()
            .ToDictionary(d => d.Id, d => d.Name);
        return (MapEmployeeViewModel(existing, departments), null);
    }

    public bool DeleteEmployee(int id)
    {
        var result = _employees.DeleteOne(e => e.Id == id);
        if (result.DeletedCount == 0) return false;

        _attendance.DeleteMany(a => a.EmployeeId == id);
        _leaves.DeleteMany(l => l.EmployeeId == id);
        return true;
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

    public LeaveRequestViewModel? ReviewLeaveRequest(int id, ReviewLeaveRequest request)
    {
        var existing = _leaves.Find(l => l.Id == id).FirstOrDefault();
        if (existing is null) return null;

        existing.Status = request.Status;
        existing.ReviewedBy = string.IsNullOrWhiteSpace(request.ReviewedBy) ? "HR Admin" : request.ReviewedBy.Trim();
        existing.ReviewerNote = request.ReviewerNote?.Trim();

        _leaves.ReplaceOne(l => l.Id == id, existing);

        var employee = _employees.Find(e => e.Id == existing.EmployeeId).FirstOrDefault();
        if (employee is not null && request.Status == LeaveStatus.Approved)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            if (existing.StartDate <= today && existing.EndDate >= today)
            {
                employee.Status = EmployeeStatus.OnLeave;
                _employees.ReplaceOne(e => e.Id == employee.Id, employee);
            }
        }

        var departments = _departments.Find(FilterDefinition<Department>.Empty)
            .ToList()
            .ToDictionary(d => d.Id, d => d.Name);
        var employees = _employees.Find(FilterDefinition<Employee>.Empty)
            .ToList()
            .ToDictionary(e => e.Id);
        return MapLeaveViewModel(existing, employees, departments);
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

    public AppUser CreateUser(string fullName, string email, string passwordHash, UserRole role)
    {
        var user = new AppUser
        {
            Id = GetNextSequence("users"),
            FullName = fullName.Trim(),
            Email = email.Trim().ToLowerInvariant(),
            PasswordHash = passwordHash,
            Role = role,
            IsVerified = false,
            CreatedAtUtc = DateTime.UtcNow
        };
        _users.InsertOne(user);
        return user;
    }

    public void MarkUserVerified(int userId)
    {
        var update = Builders<AppUser>.Update.Set(u => u.IsVerified, true);
        _users.UpdateOne(u => u.Id == userId, update);
    }

    public void SaveOtp(string email, UserRole role, string otpHash, DateTime expiresAtUtc)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var record = new OtpRecord
        {
            Email = normalized,
            Role = role,
            OtpHash = otpHash,
            ExpiresAtUtc = expiresAtUtc
        };
        _otps.ReplaceOne(o => o.Email == normalized, record, new ReplaceOptions { IsUpsert = true });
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

    private static EmployeeViewModel MapEmployeeViewModel(Employee e, IReadOnlyDictionary<int, string> departments)
    {
        return new EmployeeViewModel
        {
            Id = e.Id,
            EmployeeCode = e.EmployeeCode,
            FirstName = e.FirstName,
            LastName = e.LastName,
            Email = e.Email,
            Phone = e.Phone,
            JobTitle = e.JobTitle,
            DepartmentId = e.DepartmentId,
            DepartmentName = departments.TryGetValue(e.DepartmentId, out var name) ? name : "Unassigned",
            Location = e.Location,
            HireDate = e.HireDate,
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
