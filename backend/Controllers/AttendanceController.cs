using System.Security.Claims;
using System.Text;
using HrManagement.Backend.Authorization;
using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using HrManagement.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Backend.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class AttendanceController(HrDataStore store, AttendanceService attendanceService) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionKeys.AttendanceView)]
    public async Task<ActionResult<IEnumerable<AttendanceViewModel>>> GetAll(
        [FromQuery] DateOnly? date,
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        [FromQuery] int? employeeId,
        [FromQuery] int? departmentId,
        [FromQuery] AttendanceStatus? status,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken = default)
    {
        if (startDate.HasValue && endDate.HasValue && startDate.Value > endDate.Value)
        {
            return BadRequest(new { message = "Start date cannot be later than end date." });
        }

        var (userId, roleCode) = GetActor();
        var isSuperAdmin = string.Equals(roleCode, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase);

        var scopedIdsTask = store.GetScopedEmployeeIdsAsync(userId, roleCode, cancellationToken);
        var permsTask = isSuperAdmin
            ? Task.FromResult(new List<string>())
            : store.GetPermissionsForRoleAsync(roleCode, cancellationToken);
        var ownEmpIdTask = store.GetOwnEmployeeIdAsync(userId, cancellationToken);

        await Task.WhenAll(scopedIdsTask, permsTask, ownEmpIdTask);

        var scopedIds = scopedIdsTask.Result;
        if (scopedIds is not null && employeeId.HasValue && !scopedIds.Contains(employeeId.Value))
        {
            return Forbid();
        }

        var canViewAllGps = isSuperAdmin ||
            permsTask.Result.Contains(PermissionKeys.AttendanceManage, StringComparer.OrdinalIgnoreCase);

        var records = await store.GetAttendanceAsync(
            date,
            startDate,
            endDate,
            employeeId,
            departmentId,
            status,
            scopedIds,
            page,
            pageSize,
            cancellationToken);

        if (!canViewAllGps)
        {
            var ownEmpId = ownEmpIdTask.Result;
            foreach (var r in records.Where(r => r.EmployeeId != ownEmpId))
            {
                StripGpsCoordinates(r);
            }
        }

        return Ok(records);
    }

    [HttpGet("export")]
    [HasPermission(PermissionKeys.AttendanceView)]
    public async Task ExportCsv(
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        [FromQuery] int? employeeId,
        [FromQuery] int? departmentId,
        [FromQuery] AttendanceStatus? status,
        CancellationToken cancellationToken = default)
    {
        if (startDate.HasValue && endDate.HasValue && startDate.Value > endDate.Value)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            await Response.WriteAsJsonAsync(new { message = "Start date cannot be later than end date." }, cancellationToken);
            return;
        }

        var (userId, roleCode) = GetActor();
        var isSuperAdmin = string.Equals(roleCode, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase);

        var scopedIdsTask = store.GetScopedEmployeeIdsAsync(userId, roleCode, cancellationToken);
        var permsTask = isSuperAdmin
            ? Task.FromResult(new List<string>())
            : store.GetPermissionsForRoleAsync(roleCode, cancellationToken);
        var ownEmpIdTask = store.GetOwnEmployeeIdAsync(userId, cancellationToken);

        await Task.WhenAll(scopedIdsTask, permsTask, ownEmpIdTask);

        var scopedIds = scopedIdsTask.Result;
        if (scopedIds is not null && employeeId.HasValue && !scopedIds.Contains(employeeId.Value))
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        var canViewAllGps = isSuperAdmin ||
            permsTask.Result.Contains(PermissionKeys.AttendanceManage, StringComparer.OrdinalIgnoreCase);
        var ownEmpId = ownEmpIdTask.Result;

        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition = $"attachment; filename=\"attendance-{DateTime.UtcNow:yyyyMMdd}.csv\"";

        await using var writer = new StreamWriter(Response.Body, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), bufferSize: 64 * 1024, leaveOpen: true);
        await writer.WriteLineAsync("Date,EmployeeCode,EmployeeName,Department,Method,Shift,CheckIn,CheckOut,BreakMinutes,WorkedMinutes,OvertimeMinutes,LateMinutes,GpsStatus,Status,Notes".AsMemory(), cancellationToken);

        await store.StreamAttendanceCsvAsync(
            onRowAsync: async r =>
            {
                // Ensure non-managers never receive another employee's GPS coordinates in exports.
                if (!canViewAllGps && r.EmployeeId != ownEmpId)
                {
                    StripGpsCoordinates(r);
                }

                var gps = r.CheckInLocation?.VerificationStatus.ToString() ?? "NotRequired";
                var cols = new[]
                {
                    r.Date.ToString("yyyy-MM-dd"),
                    r.EmployeeCode,
                    r.EmployeeName,
                    r.DepartmentName,
                    r.Method.ToString(),
                    r.ShiftName ?? string.Empty,
                    r.CheckInTime ?? string.Empty,
                    r.CheckOutTime ?? string.Empty,
                    r.TotalBreakMinutes.ToString(),
                    r.WorkedMinutes.ToString(),
                    r.OvertimeMinutes.ToString(),
                    r.LateByMinutes.ToString(),
                    gps,
                    r.Status.ToString(),
                    r.Notes
                };
                await writer.WriteLineAsync(string.Join(",", cols.Select(CsvEscape)).AsMemory(), cancellationToken);
            },
            startDate: startDate,
            endDate: endDate,
            employeeId: employeeId,
            departmentId: departmentId,
            status: status,
            scopedEmployeeIds: scopedIds,
            cancellationToken: cancellationToken);

        await writer.FlushAsync(cancellationToken);
    }

    [HttpPost("check-in")]
    [HasPermission(PermissionKeys.AttendanceView)]
    public IActionResult CheckIn([FromBody] CheckInOutRequest request)
    {
        var (userId, roleCode) = GetActor();
        var empId = EnsureOwnEmployeeId(userId);
        var (record, error, statusCode) = attendanceService.CheckIn(empId, request);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        store.LogAudit(userId, User.FindFirstValue(ClaimTypes.Email) ?? "system", roleCode,
            "attendance.checkin", "Attendance", "AttendanceRecord", record!.Id.ToString(),
            null, new { record.Date, record.Method, record.CheckInTime, Gps = record.CheckInLocation?.VerificationStatus.ToString() },
            HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());

        return Ok(record);
    }

    [HttpPost("check-out")]
    [HasPermission(PermissionKeys.AttendanceView)]
    public IActionResult CheckOut([FromBody] CheckInOutRequest request)
    {
        var (userId, roleCode) = GetActor();
        var empId = EnsureOwnEmployeeId(userId);
        var (record, error, statusCode) = attendanceService.CheckOut(empId, request);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        store.LogAudit(userId, User.FindFirstValue(ClaimTypes.Email) ?? "system", roleCode,
            "attendance.checkout", "Attendance", "AttendanceRecord", record!.Id.ToString(),
            null, new { record.Date, record.CheckOutTime, record.WorkedMinutes, record.OvertimeMinutes },
            HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());

        return Ok(record);
    }

    [HttpPost("breaks/start")]
    [HasPermission(PermissionKeys.AttendanceView)]
    public IActionResult StartBreak([FromBody] BreakActionRequest? request)
    {
        var (userId, _) = GetActor();
        var empId = EnsureOwnEmployeeId(userId);
        var (record, error, statusCode) = attendanceService.StartBreak(empId, request?.Label ?? "Break");
        if (error is not null) return StatusCode(statusCode, new { message = error });
        return Ok(record);
    }

    [HttpPost("breaks/end")]
    [HasPermission(PermissionKeys.AttendanceView)]
    public IActionResult EndBreak()
    {
        var (userId, _) = GetActor();
        var empId = EnsureOwnEmployeeId(userId);
        var (record, error, statusCode) = attendanceService.EndBreak(empId);
        if (error is not null) return StatusCode(statusCode, new { message = error });
        return Ok(record);
    }

    [HttpPost]
    [HasPermission(PermissionKeys.AttendanceManage)]
    public ActionResult<AttendanceViewModel> Record([FromBody] AttendanceRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (record, error) = store.UpsertAttendance(request);
        if (error is not null) return BadRequest(new { message = error });

        var (actorId, roleCode) = GetActor();
        store.LogAudit(actorId, User.FindFirstValue(ClaimTypes.Email) ?? "system", roleCode,
            "attendance.upserted", "Attendance", "AttendanceRecord", record!.Id.ToString(),
            null, new { record.EmployeeId, record.Date, record.CheckInTime, record.CheckOutTime, record.Status },
            HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());

        return Ok(record);
    }

    [HttpPost("self")]
    public IActionResult RecordSelf()
    {
        var email = User.FindFirstValue(ClaimTypes.Email);
        var fullName = User.FindFirstValue(ClaimTypes.Name) ?? "Employee";
        if (string.IsNullOrWhiteSpace(email))
        {
            return Unauthorized(new { message = "User email claim is missing." });
        }

        var (record, action) = store.SelfRecordAttendance(email, fullName);
        var (actorId, roleCode) = GetActor();
        store.LogAudit(actorId, email, roleCode,
            $"attendance.self_{action.ToLowerInvariant()}", "Attendance", "AttendanceRecord", record.Id.ToString(),
            null, new { record.Date, action },
            HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());
        return Ok(new { action, record });
    }

    [HttpDelete("{id:int}")]
    [HasPermission(PermissionKeys.AttendanceManage)]
    public IActionResult Delete(int id)
    {
        var deleted = store.DeleteAttendance(id);
        if (!deleted) return NotFound();

        var (actorId, roleCode) = GetActor();
        store.LogAudit(actorId, User.FindFirstValue(ClaimTypes.Email) ?? "system", roleCode,
            "attendance.deleted", "Attendance", "AttendanceRecord", id.ToString(),
            null, null, HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());

        return NoContent();
    }

    // --- Office Locations ---
    [HttpGet("offices")]
    [HasPermission(PermissionKeys.AttendanceView)]
    public ActionResult<IEnumerable<OfficeLocation>> GetOffices() => Ok(attendanceService.GetOffices());

    [HttpPost("offices")]
    [HasPermission(PermissionKeys.AttendanceManage)]
    public ActionResult<OfficeLocation> CreateOffice([FromBody] OfficeLocation office)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var created = attendanceService.CreateOffice(office);
        return Ok(created);
    }

    [HttpPut("offices/{id:int}")]
    [HasPermission(PermissionKeys.AttendanceManage)]
    public ActionResult<OfficeLocation> UpdateOffice(int id, [FromBody] OfficeLocation office)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var updated = attendanceService.UpdateOffice(id, office);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpDelete("offices/{id:int}")]
    [HasPermission(PermissionKeys.AttendanceManage)]
    public IActionResult DeleteOffice(int id) => attendanceService.DeleteOffice(id) ? NoContent() : NotFound();

    // --- Shifts ---
    [HttpGet("shifts")]
    [HasPermission(PermissionKeys.AttendanceView)]
    public ActionResult<IEnumerable<ShiftDefinition>> GetShifts() => Ok(attendanceService.GetShifts());

    [HttpPost("shifts")]
    [HasPermission(PermissionKeys.AttendanceManage)]
    public ActionResult<ShiftDefinition> CreateShift([FromBody] ShiftDefinition shift)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (created, error) = attendanceService.CreateShift(shift);
        if (error is not null) return Conflict(new { message = error });
        return Ok(created);
    }

    [HttpPut("shifts/{id:int}")]
    [HasPermission(PermissionKeys.AttendanceManage)]
    public ActionResult<ShiftDefinition> UpdateShift(int id, [FromBody] ShiftDefinition shift)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (updated, error) = attendanceService.UpdateShift(id, shift);
        if (error is not null) return Conflict(new { message = error });
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpDelete("shifts/{id:int}")]
    [HasPermission(PermissionKeys.AttendanceManage)]
    public IActionResult DeleteShift(int id) => attendanceService.DeleteShift(id) ? NoContent() : NotFound();

    // --- Corrections ---
    [HttpGet("corrections")]
    [HasPermission(PermissionKeys.AttendanceView)]
    public ActionResult<IEnumerable<AttendanceCorrectionViewModel>> GetCorrections()
    {
        var (userId, roleCode) = GetActor();
        var scopedIds = store.GetScopedEmployeeIds(userId, roleCode);
        return Ok(attendanceService.GetCorrections(scopedIds));
    }

    [HttpPost("corrections")]
    [HasPermission(PermissionKeys.AttendanceView)]
    public ActionResult<AttendanceCorrectionRequest> CreateCorrection([FromBody] CreateCorrectionRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (userId, roleCode) = GetActor();
        var empId = EnsureOwnEmployeeId(userId);
        var created = attendanceService.CreateCorrection(empId, request);

        store.LogAudit(userId, User.FindFirstValue(ClaimTypes.Email) ?? "system", roleCode,
            "attendance.correction_requested", "Attendance", "AttendanceCorrection", created.Id.ToString(),
            null, new { created.Date, created.Reason }, HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());

        return Ok(created);
    }

    [HttpPatch("corrections/{id:int}/review")]
    [HasPermission(PermissionKeys.AttendanceApprove)]
    public ActionResult<AttendanceCorrectionRequest> ReviewCorrection(int id, [FromBody] ReviewCorrectionRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (actorId, roleCode) = GetActor();
        var actorName = User.FindFirstValue(ClaimTypes.Name) ?? "Approver";

        var (updated, error) = attendanceService.ReviewCorrectionAtomic(id, request, actorId, actorName);
        if (error is not null) return Conflict(new { message = error });
        if (updated is null) return NotFound();

        store.LogAudit(actorId, User.FindFirstValue(ClaimTypes.Email) ?? "system", roleCode,
            $"attendance.correction_{request.Status.ToString().ToLowerInvariant()}", "Attendance", "AttendanceCorrection", updated.Id.ToString(),
            new { Status = nameof(CorrectionStatus.Pending) }, new { Status = updated.Status.ToString(), updated.ReviewerComment },
            HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());

        return Ok(updated);
    }

    private (int UserId, string RoleCode) GetActor()
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId);
        var roleCode = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        return (userId, roleCode);
    }

    private int? ResolveOwnEmployeeId(int userId)
    {
        var user = store.FindUserById(userId);
        if (user is null) return null;
        return user.EmployeeId ?? store.FindEmployeeByEmail(user.Email)?.Id;
    }

    private int EnsureOwnEmployeeId(int userId)
    {
        var id = ResolveOwnEmployeeId(userId);
        if (id.HasValue) return id.Value;
        var email = User.FindFirstValue(ClaimTypes.Email) ?? $"user-{userId}@local";
        var fullName = User.FindFirstValue(ClaimTypes.Name) ?? "Employee";
        var (record, _) = store.SelfRecordAttendance(email, fullName);
        return record.EmployeeId;
    }

    private bool CanViewAllGps(string roleCode)
    {
        return string.Equals(roleCode, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase) ||
               store.GetPermissionsForRole(roleCode).Contains(PermissionKeys.AttendanceManage, StringComparer.OrdinalIgnoreCase);
    }

    private static void StripGpsCoordinates(AttendanceViewModel r)
    {
        if (r.CheckInLocation is not null)
        {
            r.CheckInLocation.Latitude = null;
            r.CheckInLocation.Longitude = null;
        }
        if (r.CheckOutLocation is not null)
        {
            r.CheckOutLocation.Latitude = null;
            r.CheckOutLocation.Longitude = null;
        }
    }

    private static string CsvEscape(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return value;
    }
}
