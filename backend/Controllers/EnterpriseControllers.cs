using System.Security.Claims;
using HrManagement.Backend.Authorization;
using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using HrManagement.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Backend.Controllers;

// === Phase 8: Performance ===
[ApiController]
[Authorize]
[Route("api/performance")]
public class PerformanceController(
    EnterpriseModulesService service,
    HrDataStore store,
    PlatformModulesService notifications) : ControllerBase
{
    [HttpGet("overview")]
    [HasPermission(PermissionKeys.PerformanceView)]
    public IActionResult GetOverview()
    {
        var (uid, role) = GetActor(User);
        var scoped = store.GetScopedEmployeeIds(uid, role);
        return Ok(new
        {
            goals = service.GetGoals(scoped),
            reviews = service.GetReviews(scoped)
        });
    }

    [HttpGet("goals")]
    [HasPermission(PermissionKeys.PerformanceView)]
    public ActionResult<IEnumerable<EmployeeGoal>> GetGoals()
    {
        var (uid, role) = GetActor(User);
        return Ok(service.GetGoals(store.GetScopedEmployeeIds(uid, role)));
    }

    [HttpPost("goals")]
    [HasPermission(PermissionKeys.PerformanceView)]
    public ActionResult<EmployeeGoal> CreateGoal([FromBody] EmployeeGoal goal)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (uid, role) = GetActor(User);
        var scoped = store.GetScopedEmployeeIds(uid, role);
        if (scoped is not null)
        {
            if (goal.EmployeeId <= 0)
            {
                var user = store.FindUserById(uid);
                var ownEmpId = user?.EmployeeId ?? (user is null ? null : store.FindEmployeeByEmail(user.Email)?.Id);
                if (ownEmpId.HasValue) goal.EmployeeId = ownEmpId.Value;
            }
            if (!scoped.Contains(goal.EmployeeId))
            {
                return Forbid();
            }
        }
        var created = service.CreateGoal(goal);
        notifications.NotifyEmployeeSafe(created.EmployeeId, "New Goal Assigned", "A new performance goal has been added to your profile.", "Performance", created.Id, "/performance");
        return Ok(created);
    }

    [HttpPatch("goals/{id:int}/progress")]
    [HasPermission(PermissionKeys.PerformanceView)]
    public IActionResult UpdateProgress(int id, [FromQuery] int percent, [FromQuery] string status = "InProgress")
    {
        var existing = service.GetGoalById(id);
        if (existing is null) return NotFound();

        var (uid, role) = GetActor(User);
        var scoped = store.GetScopedEmployeeIds(uid, role);
        if (scoped is not null && !scoped.Contains(existing.EmployeeId))
        {
            return Forbid();
        }

        var updated = service.UpdateGoalProgress(id, percent, status);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpGet("reviews")]
    [HasPermission(PermissionKeys.PerformanceView)]
    public ActionResult<IEnumerable<PerformanceReview>> GetReviews()
    {
        var (uid, role) = GetActor(User);
        return Ok(service.GetReviews(store.GetScopedEmployeeIds(uid, role)));
    }

    [HttpPost("reviews")]
    [HasPermission(PermissionKeys.PerformanceManage)]
    public ActionResult<PerformanceReview> CreateReview([FromBody] PerformanceReview review)
    {
        var (uid, _) = GetActor(User);
        review.ReviewedByUserId = uid;
        return Ok(service.CreateReview(review));
    }

    private static (int UserId, string Role) GetActor(ClaimsPrincipal user)
    {
        _ = int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        return (uid, user.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee));
    }
}

// === Phase 9: Recruitment ===
[ApiController]
[Authorize]
[Route("api/recruitment")]
public class RecruitmentController(EnterpriseModulesService service, HrDataStore store) : ControllerBase
{
    [HttpGet("overview")]
    [HasPermission(PermissionKeys.RecruitmentManage)]
    public IActionResult GetOverview([FromQuery] int? jobId)
    {
        return Ok(new
        {
            jobs = service.GetJobs(),
            candidates = service.GetCandidates(jobId)
        });
    }

    [HttpGet("jobs")]
    [HasPermission(PermissionKeys.RecruitmentManage)]
    public ActionResult<IEnumerable<JobOpening>> GetJobs() => Ok(service.GetJobs());

    [HttpPost("jobs")]
    [HasPermission(PermissionKeys.RecruitmentManage)]
    public ActionResult<JobOpening> CreateJob([FromBody] JobOpening job)
    {
        var created = service.CreateJob(job);
        Audit(User, store, "recruitment.job_created", "Recruitment", "JobOpening", created.Id.ToString());
        return Ok(created);
    }

    [HttpGet("candidates")]
    [HasPermission(PermissionKeys.RecruitmentManage)]
    public ActionResult<IEnumerable<CandidateRecord>> GetCandidates([FromQuery] int? jobId) => Ok(service.GetCandidates(jobId));

    [HttpPost("candidates")]
    [HasPermission(PermissionKeys.RecruitmentManage)]
    public ActionResult<CandidateRecord> CreateCandidate([FromBody] CandidateRecord c) => Ok(service.CreateCandidate(c));

    [HttpPatch("candidates/{id:int}/stage")]
    [HasPermission(PermissionKeys.RecruitmentManage)]
    public IActionResult UpdateStage(int id, [FromQuery] CandidateStage stage)
    {
        var updated = service.UpdateCandidateStage(id, stage);
        if (updated is null) return NotFound();
        Audit(User, store, "recruitment.stage_updated", "Recruitment", "Candidate", id.ToString(), new { stage = stage.ToString() });
        return Ok(updated);
    }

    [HttpGet("interviews")]
    [HasPermission(PermissionKeys.RecruitmentManage)]
    public ActionResult<IEnumerable<InterviewSchedule>> GetInterviews() => Ok(service.GetInterviews());

    [HttpPost("interviews")]
    [HasPermission(PermissionKeys.RecruitmentManage)]
    public ActionResult<InterviewSchedule> ScheduleInterview([FromBody] InterviewSchedule i) => Ok(service.ScheduleInterview(i));

    internal static void Audit(ClaimsPrincipal user, HrDataStore store, string action, string module, string entity, string id, object? after = null)
    {
        _ = int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        store.LogAudit(uid, user.FindFirstValue(ClaimTypes.Email) ?? "system", user.FindFirstValue(ClaimTypes.Role) ?? "unknown", action, module, entity, id, null, after);
    }
}

// === Phase 10: Training ===
[ApiController]
[Authorize]
[Route("api/training")]
public class TrainingController(
    EnterpriseModulesService service,
    HrDataStore store,
    PlatformModulesService notifications) : ControllerBase
{
    [HttpGet("programs")]
    public ActionResult<IEnumerable<TrainingProgram>> GetPrograms() => Ok(service.GetTrainingPrograms());

    [HttpPost("programs")]
    [HasPermission(PermissionKeys.TrainingManage)]
    public ActionResult<TrainingProgram> CreateProgram([FromBody] TrainingProgram p) => Ok(service.CreateTrainingProgram(p));

    [HttpGet("enrollments")]
    public ActionResult<IEnumerable<TrainingEnrollment>> GetEnrollments()
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        return Ok(service.GetEnrollments(store.GetScopedEmployeeIds(uid, role)));
    }

    [HttpPost("programs/{programId:int}/enroll")]
    public IActionResult Enroll(int programId, [FromQuery] int employeeId, [FromQuery] string employeeName)
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var canManage = string.Equals(role, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase) ||
                        store.GetPermissionsForRole(role).Contains(PermissionKeys.TrainingManage, StringComparer.OrdinalIgnoreCase);
        var scoped = canManage ? null : store.GetScopedEmployeeIds(uid, role);
        if (scoped is not null && !scoped.Contains(employeeId))
        {
            return Forbid();
        }

        var (e, err) = service.EnrollEmployee(programId, employeeId, employeeName);
        if (err is not null) return Conflict(new { message = err });
        notifications.NotifyEmployeeSafe(employeeId, "Training Enrollment", "You have been enrolled in a new training program.", "Training", programId, "/training");
        return Ok(e);
    }

    [HttpPatch("enrollments/{id:int}/progress")]
    public IActionResult UpdateProgress(int id, [FromQuery] int percent, [FromQuery] string? feedback)
    {
        var existing = service.GetEnrollmentById(id);
        if (existing is null) return NotFound();

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var canManage = string.Equals(role, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase) ||
                        store.GetPermissionsForRole(role).Contains(PermissionKeys.TrainingManage, StringComparer.OrdinalIgnoreCase);
        var scoped = canManage ? null : store.GetScopedEmployeeIds(uid, role);
        if (scoped is not null && !scoped.Contains(existing.EmployeeId))
        {
            return Forbid();
        }

        var updated = service.CompleteEnrollment(id, percent, feedback);
        return updated is null ? NotFound() : Ok(updated);
    }
}

// === Phase 11: Assets ===
[ApiController]
[Authorize]
[Route("api/assets")]
public class AssetsController(
    EnterpriseModulesService service,
    HrDataStore store,
    PlatformModulesService notifications) : ControllerBase
{
    [HttpGet]
    public ActionResult<IEnumerable<CompanyAsset>> GetAssets()
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var canManage = string.Equals(role, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase) ||
                        store.GetPermissionsForRole(role).Contains(PermissionKeys.AssetManage, StringComparer.OrdinalIgnoreCase);
        var scoped = canManage ? null : store.GetScopedEmployeeIds(uid, role);
        return Ok(service.GetAssets(scoped));
    }

    [HttpPost]
    [HasPermission(PermissionKeys.AssetManage)]
    public IActionResult CreateAsset([FromBody] CompanyAsset a)
    {
        var (created, err) = service.CreateAsset(a);
        if (err is not null) return Conflict(new { message = err });
        RecruitmentController.Audit(User, store, "asset.created", "Assets", "Asset", created!.Id.ToString());
        return Ok(created);
    }

    [HttpPost("{id:int}/assign")]
    [HasPermission(PermissionKeys.AssetManage)]
    public IActionResult Assign(int id, [FromQuery] int employeeId, [FromQuery] string employeeName, [FromQuery] string notes = "")
    {
        var (updated, err) = service.AssignAssetAtomic(id, employeeId, employeeName, notes);
        if (err is not null) return Conflict(new { message = err });
        RecruitmentController.Audit(User, store, "asset.assigned", "Assets", "Asset", id.ToString(), new { employeeId, employeeName });
        notifications.NotifyEmployeeSafe(employeeId, "Asset Assigned", $"Company asset {updated!.Name} has been assigned to you.", "Assets", updated.Id, "/assets");
        return Ok(updated);
    }

    [HttpPost("{id:int}/return")]
    [HasPermission(PermissionKeys.AssetManage)]
    public IActionResult Return(int id)
    {
        var (updated, err) = service.ReturnAssetAtomic(id);
        if (err is not null) return Conflict(new { message = err });
        RecruitmentController.Audit(User, store, "asset.returned", "Assets", "Asset", id.ToString());
        return Ok(updated);
    }
}

// === Phase 12: Expenses ===
[ApiController]
[Authorize]
[Route("api/expenses")]
public class ExpensesController(
    EnterpriseModulesService service,
    HrDataStore store,
    PlatformModulesService notifications) : ControllerBase
{
    [HttpGet]
    public ActionResult<IEnumerable<ExpenseClaim>> GetAll()
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        return Ok(service.GetExpenses(store.GetScopedEmployeeIds(uid, role)));
    }

    [HttpPost]
    public ActionResult<ExpenseClaim> Submit([FromBody] ExpenseClaim claim)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var scoped = store.GetScopedEmployeeIds(uid, role);
        if (scoped is not null)
        {
            var user = store.FindUserById(uid);
            var ownEmpId = user?.EmployeeId ?? (user is null ? null : store.FindEmployeeByEmail(user.Email)?.Id);
            if (claim.EmployeeId <= 0 && ownEmpId.HasValue)
            {
                claim.EmployeeId = ownEmpId.Value;
            }
            if (!scoped.Contains(claim.EmployeeId))
            {
                return Forbid();
            }
        }
        var created = service.SubmitExpense(claim, uid);
        RecruitmentController.Audit(User, store, "expense.submitted", "Expenses", "ExpenseClaim", created.Id.ToString(), new { created.Amount, created.Currency });
        return Ok(created);
    }

    [HttpPatch("{id:int}/review")]
    [HasPermission(PermissionKeys.ExpenseApprove)]
    public IActionResult Review(int id, [FromQuery] ExpenseStatus status, [FromQuery] string? comment)
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        var (updated, err, code) = service.ReviewExpenseAtomic(id, status, uid, comment);
        if (err is not null) return StatusCode(code, new { message = err });
        if (updated is null) return NotFound();
        RecruitmentController.Audit(User, store, $"expense.{status.ToString().ToLowerInvariant()}", "Expenses", "ExpenseClaim", id.ToString(), new { status = status.ToString(), comment });
        notifications.NotifyEmployeeSafe(updated.EmployeeId, "Expense Claim Updated", $"Your expense claim status is now {status}.", "Expenses", updated.Id, "/expenses");
        return Ok(updated);
    }
}

