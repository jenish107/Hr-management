using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace HrManagement.Backend.Services;

public sealed class AttendanceService
{
    private readonly HrDataStore _store;
    private readonly IMongoCollection<AttendanceRecord> _attendance;
    private readonly IMongoCollection<OfficeLocation> _offices;
    private readonly IMongoCollection<ShiftDefinition> _shifts;
    private readonly IMongoCollection<AttendanceCorrectionRequest> _corrections;
    private readonly IMongoCollection<Employee> _employees;
    private readonly IMongoCollection<Department> _departments;

    public AttendanceService(IOptions<MongoDbSettings> options, HrDataStore store)
    {
        _store = store;
        var settings = options.Value;
        var client = new MongoClient(settings.ConnectionString);
        var db = client.GetDatabase(settings.DatabaseName);

        _attendance = db.GetCollection<AttendanceRecord>("attendance_records");
        _offices = db.GetCollection<OfficeLocation>("office_locations");
        _shifts = db.GetCollection<ShiftDefinition>("shifts");
        _corrections = db.GetCollection<AttendanceCorrectionRequest>("attendance_correction_requests");
        _employees = db.GetCollection<Employee>("employees");
        _departments = db.GetCollection<Department>("departments");

        SeedDefaultsIfEmpty();
        EnsureIndexes();
    }

    private void SeedDefaultsIfEmpty()
    {
        if (_offices.CountDocuments(FilterDefinition<OfficeLocation>.Empty) == 0)
        {
            _offices.InsertOne(new OfficeLocation
            {
                Id = _store.AllocateNextId("office_locations"),
                Name = "Headquarters",
                Address = "100 Main Street, Suite 400",
                Latitude = 37.7749,
                Longitude = -122.4194,
                GeofenceRadiusMeters = 150,
                MaxAccuracyMeters = 100,
                AllowWebAttendance = true,
                AllowGpsAttendance = true,
                AllowRemoteAttendance = true,
                IsActive = true
            });
        }

        if (_shifts.CountDocuments(FilterDefinition<ShiftDefinition>.Empty) == 0)
        {
            _shifts.InsertMany([
                new ShiftDefinition
                {
                    Id = _store.AllocateNextId("shifts"),
                    Name = "General Day Shift",
                    Code = "DAY-09",
                    StartTime = "09:00",
                    EndTime = "17:30",
                    IsOvernight = false,
                    IsFlexible = false,
                    GracePeriodMinutes = 15,
                    HalfDayHoursThreshold = 4.0m,
                    FullDayHours = 8.0m,
                    IsDefault = true,
                    IsActive = true
                },
                new ShiftDefinition
                {
                    Id = _store.AllocateNextId("shifts"),
                    Name = "Flexible Remote Shift",
                    Code = "FLEX-RM",
                    StartTime = "08:00",
                    EndTime = "20:00",
                    IsOvernight = false,
                    IsFlexible = true,
                    GracePeriodMinutes = 60,
                    HalfDayHoursThreshold = 4.0m,
                    FullDayHours = 8.0m,
                    IsDefault = false,
                    IsActive = true
                },
                new ShiftDefinition
                {
                    Id = _store.AllocateNextId("shifts"),
                    Name = "Night Support Shift",
                    Code = "NIGHT-22",
                    StartTime = "22:00",
                    EndTime = "06:30",
                    IsOvernight = true,
                    IsFlexible = false,
                    GracePeriodMinutes = 15,
                    HalfDayHoursThreshold = 4.0m,
                    FullDayHours = 8.0m,
                    IsDefault = false,
                    IsActive = true
                }
            ]);
        }
    }

    private void EnsureIndexes()
    {
        try
        {
            _shifts.Indexes.CreateOne(new CreateIndexModel<ShiftDefinition>(
                Builders<ShiftDefinition>.IndexKeys.Ascending(s => s.Code),
                new CreateIndexOptions { Unique = true, Name = "ux_shifts_code" }));
        }
        catch { }

        try
        {
            _corrections.Indexes.CreateOne(new CreateIndexModel<AttendanceCorrectionRequest>(
                Builders<AttendanceCorrectionRequest>.IndexKeys.Ascending(c => c.EmployeeId).Ascending(c => c.Status),
                new CreateIndexOptions { Name = "ix_attendance_corr_emp_status" }));
        }
        catch { }
    }

    public static double CalculateHaversineMeters(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6_371_000;
        var dLat = ToRad(lat2 - lat1);
        var dLon = ToRad(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRad(lat1)) * Math.Cos(ToRad(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return Math.Round(R * c, 1);
    }

    private static double ToRad(double deg) => deg * (Math.PI / 180.0);

    private (DateTime LocalNow, string TimezoneId) GetCompanyNow()
    {
        var settings = _store.GetCompanySettings();
        var tzId = string.IsNullOrWhiteSpace(settings.DefaultTimezone) ? "UTC" : settings.DefaultTimezone;
        var utcNow = DateTime.UtcNow;
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(tzId);
            return (TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz), tzId);
        }
        catch
        {
            return (utcNow, "UTC");
        }
    }

    private ShiftDefinition? ResolveShiftForEmployee(Employee emp)
    {
        var shifts = _shifts.Find(s => s.IsActive).ToList();
        if (!string.IsNullOrWhiteSpace(emp.TeamName))
        {
            var teamMatch = shifts.FirstOrDefault(s =>
                s.DepartmentId == emp.DepartmentId &&
                s.TeamName.Equals(emp.TeamName, StringComparison.OrdinalIgnoreCase));
            if (teamMatch is not null) return teamMatch;
        }

        var deptMatch = shifts.FirstOrDefault(s => s.DepartmentId == emp.DepartmentId && string.IsNullOrWhiteSpace(s.TeamName));
        if (deptMatch is not null) return deptMatch;

        return shifts.FirstOrDefault(s => s.IsDefault) ?? shifts.FirstOrDefault();
    }

    private AttendanceLocationSnapshot VerifyGpsLocation(CheckInOutRequest req)
    {
        if (req.Method != AttendanceMethod.GPS)
        {
            return new AttendanceLocationSnapshot { VerificationStatus = GpsVerificationStatus.NotRequired };
        }

        if (req.PermissionDenied || !req.Latitude.HasValue || !req.Longitude.HasValue)
        {
            return new AttendanceLocationSnapshot
            {
                VerificationStatus = GpsVerificationStatus.PermissionDenied,
                VerifiedAtUtc = DateTime.UtcNow,
                FailureReason = "Location permission denied or coordinates missing."
            };
        }

        var office = req.OfficeLocationId.HasValue
            ? _offices.Find(o => o.Id == req.OfficeLocationId.Value && o.IsActive).FirstOrDefault()
            : _offices.Find(o => o.IsActive).FirstOrDefault();

        if (office is null)
        {
            return new AttendanceLocationSnapshot
            {
                Latitude = req.Latitude,
                Longitude = req.Longitude,
                AccuracyMeters = req.AccuracyMeters,
                VerificationStatus = GpsVerificationStatus.OutsideGeofence,
                VerifiedAtUtc = DateTime.UtcNow,
                FailureReason = "No active office location configured."
            };
        }

        if (req.AccuracyMeters.HasValue && req.AccuracyMeters.Value > office.MaxAccuracyMeters)
        {
            return new AttendanceLocationSnapshot
            {
                Latitude = req.Latitude,
                Longitude = req.Longitude,
                AccuracyMeters = req.AccuracyMeters,
                OfficeLocationId = office.Id,
                OfficeName = office.Name,
                VerificationStatus = GpsVerificationStatus.InaccurateLocation,
                VerifiedAtUtc = DateTime.UtcNow,
                FailureReason = $"GPS accuracy ({req.AccuracyMeters:0}m) exceeds allowed threshold ({office.MaxAccuracyMeters}m)."
            };
        }

        var distance = CalculateHaversineMeters(req.Latitude.Value, req.Longitude.Value, office.Latitude, office.Longitude);
        var withinFence = distance <= office.GeofenceRadiusMeters;

        return new AttendanceLocationSnapshot
        {
            Latitude = req.Latitude,
            Longitude = req.Longitude,
            AccuracyMeters = req.AccuracyMeters,
            DistanceMeters = distance,
            OfficeLocationId = office.Id,
            OfficeName = office.Name,
            VerificationStatus = withinFence ? GpsVerificationStatus.Verified : GpsVerificationStatus.OutsideGeofence,
            VerifiedAtUtc = DateTime.UtcNow,
            FailureReason = withinFence ? null : $"Distance ({distance:0}m) exceeds geofence radius ({office.GeofenceRadiusMeters}m)."
        };
    }

    public (AttendanceViewModel? Record, string? Error, int StatusCode) CheckIn(int employeeId, CheckInOutRequest request)
    {
        var emp = _employees.Find(e => e.Id == employeeId).FirstOrDefault();
        if (emp is null) return (null, "Employee record not found.", 404);

        var (localNow, tzId) = GetCompanyNow();
        var today = DateOnly.FromDateTime(localNow);
        var existing = _attendance.Find(a => a.EmployeeId == employeeId && a.Date == today).FirstOrDefault();
        if (existing is not null && !string.IsNullOrEmpty(existing.CheckInTime))
        {
            return (null, "You have already checked in today.", 409);
        }

        var location = VerifyGpsLocation(request);
        if (request.Method == AttendanceMethod.GPS && location.VerificationStatus != GpsVerificationStatus.Verified)
        {
            return (null, location.FailureReason ?? "GPS verification failed.", 400);
        }

        var shift = ResolveShiftForEmployee(emp);
        var nowTimeStr = localNow.ToString("HH:mm");
        var isLate = false;
        var lateBy = 0;

        if (shift is not null && !shift.IsFlexible && TimeOnly.TryParse(shift.StartTime, out var shiftStart))
        {
            var graceTime = shiftStart.AddMinutes(shift.GracePeriodMinutes);
            var localTimeOnly = TimeOnly.FromDateTime(localNow);
            if (localTimeOnly > graceTime)
            {
                isLate = true;
                lateBy = (int)Math.Max(0, (localTimeOnly - shiftStart).TotalMinutes);
            }
        }

        var status = request.Method == AttendanceMethod.Remote
            ? AttendanceStatus.Remote
            : isLate
                ? AttendanceStatus.Late
                : AttendanceStatus.Present;

        var record = new AttendanceRecord
        {
            Id = _store.AllocateNextId("attendance_records"),
            EmployeeId = employeeId,
            Date = today,
            CheckInTime = nowTimeStr,
            CheckInUtc = DateTime.UtcNow,
            Timezone = tzId,
            Method = request.Method,
            ShiftId = shift?.Id,
            ShiftName = shift?.Name,
            IsLate = isLate,
            LateByMinutes = lateBy,
            CheckInLocation = location,
            Status = status,
            Notes = request.Notes.Trim()
        };

        try
        {
            _attendance.InsertOne(record);
        }
        catch (MongoWriteException)
        {
            return (null, "Duplicate check-in prevented. You have already checked in today.", 409);
        }

        return (MapAttendance(record, emp), null, 200);
    }

    public (AttendanceViewModel? Record, string? Error, int StatusCode) CheckOut(int employeeId, CheckInOutRequest request)
    {
        var emp = _employees.Find(e => e.Id == employeeId).FirstOrDefault();
        if (emp is null) return (null, "Employee record not found.", 404);

        var (localNow, _) = GetCompanyNow();
        var today = DateOnly.FromDateTime(localNow);
        var existing = _attendance.Find(a => a.EmployeeId == employeeId && a.Date == today).FirstOrDefault();
        if (existing is null || string.IsNullOrEmpty(existing.CheckInTime))
        {
            return (null, "Cannot check out before checking in today.", 400);
        }
        if (!string.IsNullOrEmpty(existing.CheckOutTime))
        {
            return (null, "You have already checked out today.", 409);
        }

        var location = VerifyGpsLocation(request);
        if (request.Method == AttendanceMethod.GPS && location.VerificationStatus != GpsVerificationStatus.Verified)
        {
            return (null, location.FailureReason ?? "GPS verification failed.", 400);
        }

        var utcNow = DateTime.UtcNow;
        var breaks = existing.Breaks ?? [];
        foreach (var b in breaks.Where(x => x.EndUtc is null))
        {
            b.EndUtc = utcNow;
            b.DurationMinutes = (int)Math.Max(0, (utcNow - b.StartUtc).TotalMinutes);
        }
        var totalBreakMin = breaks.Sum(b => b.DurationMinutes);

        var startUtc = existing.CheckInUtc ?? utcNow;
        var totalElapsedMin = (int)Math.Max(0, (utcNow - startUtc).TotalMinutes);
        var workedMin = Math.Max(0, totalElapsedMin - totalBreakMin);

        var shift = existing.ShiftId.HasValue
            ? _shifts.Find(s => s.Id == existing.ShiftId.Value).FirstOrDefault()
            : ResolveShiftForEmployee(emp);

        var fullDayMin = (int)((shift?.FullDayHours ?? 8.0m) * 60);
        var halfDayMin = (int)((shift?.HalfDayHoursThreshold ?? 4.0m) * 60);
        var overtimeMin = Math.Max(0, workedMin - fullDayMin);

        var finalStatus = existing.Status;
        if (workedMin > 0 && workedMin < halfDayMin)
        {
            finalStatus = AttendanceStatus.HalfDay;
        }

        var filter = Builders<AttendanceRecord>.Filter.And(
            Builders<AttendanceRecord>.Filter.Eq(a => a.Id, existing.Id),
            Builders<AttendanceRecord>.Filter.Eq(a => a.CheckOutTime, null));

        var update = Builders<AttendanceRecord>.Update
            .Set(a => a.CheckOutTime, localNow.ToString("HH:mm"))
            .Set(a => a.CheckOutUtc, utcNow)
            .Set(a => a.Breaks, breaks)
            .Set(a => a.TotalBreakMinutes, totalBreakMin)
            .Set(a => a.WorkedMinutes, workedMin)
            .Set(a => a.OvertimeMinutes, overtimeMin)
            .Set(a => a.CheckOutLocation, location)
            .Set(a => a.Status, finalStatus);

        var updated = _attendance.FindOneAndUpdate(
            filter,
            update,
            new FindOneAndUpdateOptions<AttendanceRecord> { ReturnDocument = ReturnDocument.After });

        if (updated is null)
        {
            return (null, "Concurrent check-out detected; already checked out.", 409);
        }

        return (MapAttendance(updated, emp), null, 200);
    }

    public (AttendanceViewModel? Record, string? Error, int StatusCode) StartBreak(int employeeId, string label)
    {
        var emp = _employees.Find(e => e.Id == employeeId).FirstOrDefault();
        if (emp is null) return (null, "Employee record not found.", 404);

        var (localNow, _) = GetCompanyNow();
        var today = DateOnly.FromDateTime(localNow);
        var existing = _attendance.Find(a => a.EmployeeId == employeeId && a.Date == today).FirstOrDefault();
        if (existing is null || !string.IsNullOrEmpty(existing.CheckOutTime))
        {
            return (null, "Breaks can only be started during an active check-in.", 400);
        }

        if ((existing.Breaks ?? []).Any(b => b.EndUtc is null))
        {
            return (null, "You already have an active break in progress.", 409);
        }

        var newBreak = new AttendanceBreak
        {
            Label = string.IsNullOrWhiteSpace(label) ? "Break" : label.Trim(),
            StartUtc = DateTime.UtcNow
        };

        var updated = _attendance.FindOneAndUpdate(
            a => a.Id == existing.Id,
            Builders<AttendanceRecord>.Update.Push(a => a.Breaks, newBreak),
            new FindOneAndUpdateOptions<AttendanceRecord> { ReturnDocument = ReturnDocument.After });

        return updated is null
            ? (null, "Unable to start break.", 400)
            : (MapAttendance(updated, emp), null, 200);
    }

    public (AttendanceViewModel? Record, string? Error, int StatusCode) EndBreak(int employeeId)
    {
        var emp = _employees.Find(e => e.Id == employeeId).FirstOrDefault();
        if (emp is null) return (null, "Employee record not found.", 404);

        var (localNow, _) = GetCompanyNow();
        var today = DateOnly.FromDateTime(localNow);
        var existing = _attendance.Find(a => a.EmployeeId == employeeId && a.Date == today).FirstOrDefault();
        if (existing is null) return (null, "No active attendance record found for today.", 404);

        var breaks = existing.Breaks ?? [];
        var openBreak = breaks.LastOrDefault(b => b.EndUtc is null);
        if (openBreak is null) return (null, "No active break to end.", 400);

        openBreak.EndUtc = DateTime.UtcNow;
        openBreak.DurationMinutes = (int)Math.Max(0, (openBreak.EndUtc.Value - openBreak.StartUtc).TotalMinutes);
        var totalBreakMin = breaks.Sum(b => b.DurationMinutes);

        var updated = _attendance.FindOneAndUpdate(
            a => a.Id == existing.Id,
            Builders<AttendanceRecord>.Update
                .Set(a => a.Breaks, breaks)
                .Set(a => a.TotalBreakMinutes, totalBreakMin),
            new FindOneAndUpdateOptions<AttendanceRecord> { ReturnDocument = ReturnDocument.After });

        return updated is null
            ? (null, "Unable to end break.", 400)
            : (MapAttendance(updated, emp), null, 200);
    }

    public List<OfficeLocation> GetOffices() => _offices.Find(FilterDefinition<OfficeLocation>.Empty).SortBy(o => o.Id).ToList();

    public OfficeLocation CreateOffice(OfficeLocation office)
    {
        office.Id = _store.AllocateNextId("office_locations");
        office.Name = office.Name.Trim();
        office.Address = office.Address.Trim();
        _offices.InsertOne(office);
        return office;
    }

    public OfficeLocation? UpdateOffice(int id, OfficeLocation office)
    {
        var existing = _offices.Find(o => o.Id == id).FirstOrDefault();
        if (existing is null) return null;
        office.Id = id;
        office.Name = office.Name.Trim();
        office.Address = office.Address.Trim();
        _offices.ReplaceOne(o => o.Id == id, office);
        return office;
    }

    public bool DeleteOffice(int id) => _offices.DeleteOne(o => o.Id == id).DeletedCount > 0;

    public List<ShiftDefinition> GetShifts() => _shifts.Find(FilterDefinition<ShiftDefinition>.Empty).SortBy(s => s.Id).ToList();

    public (ShiftDefinition? Shift, string? Error) CreateShift(ShiftDefinition shift)
    {
        shift.Code = shift.Code.Trim().ToUpperInvariant();
        if (_shifts.CountDocuments(s => s.Code == shift.Code) > 0)
        {
            return (null, $"Shift code '{shift.Code}' already exists.");
        }
        shift.Id = _store.AllocateNextId("shifts");
        shift.Name = shift.Name.Trim();
        _shifts.InsertOne(shift);
        return (shift, null);
    }

    public (ShiftDefinition? Shift, string? Error) UpdateShift(int id, ShiftDefinition shift)
    {
        if (_shifts.CountDocuments(s => s.Id == id) == 0) return (null, null);
        shift.Code = shift.Code.Trim().ToUpperInvariant();
        if (_shifts.CountDocuments(s => s.Id != id && s.Code == shift.Code) > 0)
        {
            return (null, $"Shift code '{shift.Code}' is already in use.");
        }
        shift.Id = id;
        shift.Name = shift.Name.Trim();
        _shifts.ReplaceOne(s => s.Id == id, shift);
        return (shift, null);
    }

    public bool DeleteShift(int id) => _shifts.DeleteOne(s => s.Id == id).DeletedCount > 0;

    public List<AttendanceCorrectionViewModel> GetCorrections(HashSet<int>? scopedEmployeeIds)
    {
        var list = _corrections.Find(FilterDefinition<AttendanceCorrectionRequest>.Empty)
            .SortByDescending(c => c.CreatedAtUtc)
            .ToList();

        if (scopedEmployeeIds is not null)
        {
            list = list.Where(c => scopedEmployeeIds.Contains(c.EmployeeId)).ToList();
        }

        var emps = _employees.Find(FilterDefinition<Employee>.Empty).ToList().ToDictionary(e => e.Id);
        var depts = _departments.Find(FilterDefinition<Department>.Empty).ToList().ToDictionary(d => d.Id, d => d.Name);

        return list.Select(c =>
        {
            emps.TryGetValue(c.EmployeeId, out var emp);
            var deptName = emp is not null && depts.TryGetValue(emp.DepartmentId, out var dn) ? dn : "Unassigned";
            return new AttendanceCorrectionViewModel
            {
                Id = c.Id,
                EmployeeId = c.EmployeeId,
                AttendanceRecordId = c.AttendanceRecordId,
                Date = c.Date,
                RequestedCheckInTime = c.RequestedCheckInTime,
                RequestedCheckOutTime = c.RequestedCheckOutTime,
                RequestedStatus = c.RequestedStatus,
                Reason = c.Reason,
                SupportingDocumentUrl = c.SupportingDocumentUrl,
                Status = c.Status,
                ReviewedByUserId = c.ReviewedByUserId,
                ReviewedByName = c.ReviewedByName,
                ReviewerComment = c.ReviewerComment,
                ReviewedAtUtc = c.ReviewedAtUtc,
                CreatedAtUtc = c.CreatedAtUtc,
                EmployeeName = emp is null ? "Unknown" : $"{emp.FirstName} {emp.LastName}".Trim(),
                EmployeeCode = emp?.EmployeeCode ?? string.Empty,
                DepartmentName = deptName
            };
        }).ToList();
    }

    public AttendanceCorrectionRequest CreateCorrection(int employeeId, CreateCorrectionRequest req)
    {
        var existingRecord = _attendance.Find(a => a.EmployeeId == employeeId && a.Date == req.Date).FirstOrDefault();
        var item = new AttendanceCorrectionRequest
        {
            Id = _store.AllocateNextId("attendance_correction_requests"),
            EmployeeId = employeeId,
            AttendanceRecordId = existingRecord?.Id,
            Date = req.Date,
            RequestedCheckInTime = req.RequestedCheckInTime,
            RequestedCheckOutTime = req.RequestedCheckOutTime,
            RequestedStatus = req.RequestedStatus,
            Reason = req.Reason.Trim(),
            SupportingDocumentUrl = req.SupportingDocumentUrl?.Trim(),
            Status = CorrectionStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };
        _corrections.InsertOne(item);
        return item;
    }

    public (AttendanceCorrectionRequest? Correction, string? Error) ReviewCorrectionAtomic(
        int id,
        ReviewCorrectionRequest req,
        int reviewerUserId,
        string reviewerName)
    {
        var filter = Builders<AttendanceCorrectionRequest>.Filter.And(
            Builders<AttendanceCorrectionRequest>.Filter.Eq(c => c.Id, id),
            Builders<AttendanceCorrectionRequest>.Filter.Eq(c => c.Status, CorrectionStatus.Pending));

        var update = Builders<AttendanceCorrectionRequest>.Update
            .Set(c => c.Status, req.Status)
            .Set(c => c.ReviewedByUserId, reviewerUserId)
            .Set(c => c.ReviewedByName, reviewerName)
            .Set(c => c.ReviewerComment, req.ReviewerComment?.Trim())
            .Set(c => c.ReviewedAtUtc, DateTime.UtcNow);

        var updated = _corrections.FindOneAndUpdate(
            filter,
            update,
            new FindOneAndUpdateOptions<AttendanceCorrectionRequest> { ReturnDocument = ReturnDocument.After });

        if (updated is null)
        {
            var exists = _corrections.Find(c => c.Id == id).FirstOrDefault();
            if (exists is null) return (null, null);
            return (null, $"Correction request is already {exists.Status}.");
        }

        if (req.Status == CorrectionStatus.Approved)
        {
            _store.UpsertAttendance(new AttendanceRequest
            {
                EmployeeId = updated.EmployeeId,
                Date = updated.Date,
                CheckInTime = updated.RequestedCheckInTime,
                CheckOutTime = updated.RequestedCheckOutTime,
                Status = updated.RequestedStatus,
                Notes = $"Correction approved: {updated.Reason}"
            });
        }

        return (updated, null);
    }

    private AttendanceViewModel MapAttendance(AttendanceRecord r, Employee emp)
    {
        var deptName = _departments.Find(d => d.Id == emp.DepartmentId).FirstOrDefault()?.Name ?? "Unassigned";
        return new AttendanceViewModel
        {
            Id = r.Id,
            EmployeeId = r.EmployeeId,
            Date = r.Date,
            CheckInTime = r.CheckInTime,
            CheckOutTime = r.CheckOutTime,
            CheckInUtc = r.CheckInUtc,
            CheckOutUtc = r.CheckOutUtc,
            Timezone = r.Timezone,
            Method = r.Method,
            ShiftId = r.ShiftId,
            ShiftName = r.ShiftName,
            Breaks = r.Breaks,
            TotalBreakMinutes = r.TotalBreakMinutes,
            WorkedMinutes = r.WorkedMinutes,
            OvertimeMinutes = r.OvertimeMinutes,
            IsLate = r.IsLate,
            LateByMinutes = r.LateByMinutes,
            EarlyDepartureMinutes = r.EarlyDepartureMinutes,
            CheckInLocation = r.CheckInLocation,
            CheckOutLocation = r.CheckOutLocation,
            Status = r.Status,
            Notes = r.Notes,
            EmployeeName = $"{emp.FirstName} {emp.LastName}".Trim(),
            EmployeeCode = emp.EmployeeCode,
            DepartmentName = deptName
        };
    }
}

