using HrManagement.Backend.Models;
using MongoDB.Driver;

namespace HrManagement.Backend.Data.Indexes;

/// <summary>
/// Controlled startup index initialization for core HR collections.
/// Never invoke index creation inside API request handlers.
/// </summary>
public static class MongoIndexInitializer
{
    public static void EnsureIndexes(
        IMongoCollection<AppUser> users,
        IMongoCollection<Employee> employees,
        IMongoCollection<Department> departments,
        IMongoCollection<AttendanceRecord> attendance,
        IMongoCollection<LeaveRequest> leaves,
        IMongoCollection<OtpRecord> otps,
        IMongoCollection<RefreshTokenRecord> refreshTokens,
        IMongoCollection<RoleDefinition> roles,
        IMongoCollection<PermissionDefinition> permissions,
        IMongoCollection<AuditLog> auditLogs,
        IMongoCollection<Designation> designations,
        IMongoCollection<EmployeeHistoryEntry> employeeHistory)
    {
        TryCreateIndex(() => users.Indexes.CreateOne(
            new CreateIndexModel<AppUser>(
                Builders<AppUser>.IndexKeys.Ascending(u => u.Email),
                new CreateIndexOptions { Unique = true, Name = "ux_users_email" })));

        // Employees
        TryCreateIndex(() => employees.Indexes.CreateOne(
            new CreateIndexModel<Employee>(
                Builders<Employee>.IndexKeys.Ascending(e => e.Email),
                new CreateIndexOptions { Unique = true, Name = "ux_employees_email" })));

        TryCreateIndex(() => employees.Indexes.CreateOne(
            new CreateIndexModel<Employee>(
                Builders<Employee>.IndexKeys.Ascending(e => e.EmployeeCode),
                new CreateIndexOptions { Unique = true, Name = "ux_employees_code" })));

        // Compound indexes matching filter + default SortByDescending(e => e.Id) pagination
        TryCreateIndex(() => employees.Indexes.CreateOne(
            new CreateIndexModel<Employee>(
                Builders<Employee>.IndexKeys
                    .Ascending(e => e.DepartmentId)
                    .Ascending(e => e.Status)
                    .Descending(e => e.Id),
                new CreateIndexOptions { Name = "ix_employees_dept_status_id" })));

        TryCreateIndex(() => employees.Indexes.CreateOne(
            new CreateIndexModel<Employee>(
                Builders<Employee>.IndexKeys
                    .Ascending(e => e.DesignationId)
                    .Ascending(e => e.Status)
                    .Descending(e => e.Id),
                new CreateIndexOptions { Name = "ix_employees_desig_status_id" })));

        TryCreateIndex(() => employees.Indexes.CreateOne(
            new CreateIndexModel<Employee>(
                Builders<Employee>.IndexKeys
                    .Ascending(e => e.Status)
                    .Descending(e => e.Id),
                new CreateIndexOptions { Name = "ix_employees_status_id" })));

        TryCreateIndex(() => employees.Indexes.CreateOne(
            new CreateIndexModel<Employee>(
                Builders<Employee>.IndexKeys
                    .Descending(e => e.HireDate)
                    .Descending(e => e.Id),
                new CreateIndexOptions { Name = "ix_employees_hiredate_id" })));

        TryCreateIndex(() => employees.Indexes.CreateOne(
            new CreateIndexModel<Employee>(
                Builders<Employee>.IndexKeys.Ascending(e => e.ManagerId),
                new CreateIndexOptions { Name = "ix_employees_manager" })));

        TryCreateIndex(() => employees.Indexes.CreateOne(
            new CreateIndexModel<Employee>(
                Builders<Employee>.IndexKeys.Ascending(e => e.TeamLeaderId),
                new CreateIndexOptions { Name = "ix_employees_tl" })));

        // Departments
        TryCreateIndex(() => departments.Indexes.CreateOne(
            new CreateIndexModel<Department>(
                Builders<Department>.IndexKeys.Ascending(d => d.Code),
                new CreateIndexOptions { Unique = true, Name = "ux_departments_code" })));

        // Attendance
        TryCreateIndex(() => attendance.Indexes.CreateOne(
            new CreateIndexModel<AttendanceRecord>(
                Builders<AttendanceRecord>.IndexKeys.Ascending(a => a.EmployeeId).Ascending(a => a.Date),
                new CreateIndexOptions { Unique = true, Name = "ux_attendance_emp_date" })));

        TryCreateIndex(() => attendance.Indexes.CreateOne(
            new CreateIndexModel<AttendanceRecord>(
                Builders<AttendanceRecord>.IndexKeys.Ascending(a => a.Date).Ascending(a => a.Status),
                new CreateIndexOptions { Name = "ix_attendance_date_status" })));

        TryCreateIndex(() => attendance.Indexes.CreateOne(
            new CreateIndexModel<AttendanceRecord>(
                Builders<AttendanceRecord>.IndexKeys.Descending(a => a.Date).Descending(a => a.Id),
                new CreateIndexOptions { Name = "ix_attendance_date_id" })));

        // Leaves
        TryCreateIndex(() => leaves.Indexes.CreateOne(
            new CreateIndexModel<LeaveRequest>(
                Builders<LeaveRequest>.IndexKeys.Ascending(l => l.EmployeeId).Ascending(l => l.Status).Descending(l => l.CreatedAtUtc),
                new CreateIndexOptions { Name = "ix_leaves_emp_status_created" })));

        TryCreateIndex(() => leaves.Indexes.CreateOne(
            new CreateIndexModel<LeaveRequest>(
                Builders<LeaveRequest>.IndexKeys
                    .Ascending(l => l.EmployeeId)
                    .Ascending(l => l.Status)
                    .Ascending(l => l.StartDate)
                    .Ascending(l => l.EndDate),
                new CreateIndexOptions { Name = "ix_leaves_emp_status_dates" })));

        TryCreateIndex(() => leaves.Indexes.CreateOne(
            new CreateIndexModel<LeaveRequest>(
                Builders<LeaveRequest>.IndexKeys.Ascending(l => l.Status),
                new CreateIndexOptions { Name = "ix_leaves_status" })));

        TryCreateIndex(() => leaves.Indexes.CreateOne(
            new CreateIndexModel<LeaveRequest>(
                Builders<LeaveRequest>.IndexKeys.Descending(l => l.CreatedAtUtc).Descending(l => l.Id),
                new CreateIndexOptions { Name = "ix_leaves_created_id" })));

        // OTPs & Refresh Tokens
        TryCreateIndex(() => otps.Indexes.CreateOne(
            new CreateIndexModel<OtpRecord>(
                Builders<OtpRecord>.IndexKeys.Ascending(o => o.ExpiresAtUtc),
                new CreateIndexOptions { ExpireAfter = TimeSpan.Zero, Name = "ttl_otps_expires" })));

        TryCreateIndex(() => refreshTokens.Indexes.CreateOne(
            new CreateIndexModel<RefreshTokenRecord>(
                Builders<RefreshTokenRecord>.IndexKeys.Ascending(r => r.TokenHash),
                new CreateIndexOptions { Unique = true, Name = "ux_refresh_token_hash" })));

        TryCreateIndex(() => refreshTokens.Indexes.CreateOne(
            new CreateIndexModel<RefreshTokenRecord>(
                Builders<RefreshTokenRecord>.IndexKeys.Ascending(r => r.UserId).Ascending(r => r.FamilyId),
                new CreateIndexOptions { Name = "ix_refresh_user_family" })));

        TryCreateIndex(() => refreshTokens.Indexes.CreateOne(
            new CreateIndexModel<RefreshTokenRecord>(
                Builders<RefreshTokenRecord>.IndexKeys.Ascending(r => r.ExpiresAtUtc),
                new CreateIndexOptions { ExpireAfter = TimeSpan.Zero, Name = "ttl_refresh_expires" })));

        // RBAC & Audit
        TryCreateIndex(() => roles.Indexes.CreateOne(
            new CreateIndexModel<RoleDefinition>(
                Builders<RoleDefinition>.IndexKeys.Ascending(r => r.Code),
                new CreateIndexOptions { Unique = true, Name = "ux_roles_code" })));

        TryCreateIndex(() => permissions.Indexes.CreateOne(
            new CreateIndexModel<PermissionDefinition>(
                Builders<PermissionDefinition>.IndexKeys.Ascending(p => p.Key),
                new CreateIndexOptions { Unique = true, Name = "ux_permissions_key" })));

        TryCreateIndex(() => auditLogs.Indexes.CreateOne(
            new CreateIndexModel<AuditLog>(
                Builders<AuditLog>.IndexKeys.Descending(a => a.TimestampUtc),
                new CreateIndexOptions { Name = "ix_audit_timestamp" })));

        TryCreateIndex(() => auditLogs.Indexes.CreateOne(
            new CreateIndexModel<AuditLog>(
                Builders<AuditLog>.IndexKeys.Ascending(a => a.Module).Ascending(a => a.Action),
                new CreateIndexOptions { Name = "ix_audit_module_action" })));

        TryCreateIndex(() => auditLogs.Indexes.CreateOne(
            new CreateIndexModel<AuditLog>(
                Builders<AuditLog>.IndexKeys.Ascending(a => a.ActorUserId).Descending(a => a.TimestampUtc),
                new CreateIndexOptions { Name = "ix_audit_actor_ts" })));

        TryCreateIndex(() => auditLogs.Indexes.CreateOne(
            new CreateIndexModel<AuditLog>(
                Builders<AuditLog>.IndexKeys
                    .Ascending(a => a.Module)
                    .Ascending(a => a.Action)
                    .Descending(a => a.TimestampUtc),
                new CreateIndexOptions { Name = "ix_audit_module_action_ts" })));

        // Designations & History
        TryCreateIndex(() => designations.Indexes.CreateOne(
            new CreateIndexModel<Designation>(
                Builders<Designation>.IndexKeys.Ascending(d => d.Code),
                new CreateIndexOptions { Unique = true, Name = "ux_designations_code" })));

        TryCreateIndex(() => employeeHistory.Indexes.CreateOne(
            new CreateIndexModel<EmployeeHistoryEntry>(
                Builders<EmployeeHistoryEntry>.IndexKeys.Ascending(h => h.EmployeeId).Descending(h => h.TimestampUtc),
                new CreateIndexOptions { Name = "ix_emp_history_emp_ts" })));
    }

    private static void TryCreateIndex(Action createAction)
    {
        try
        {
            createAction();
        }
        catch
        {
            // Avoid blocking startup if legacy duplicate data or index options conflict;
            // verify and clean up indexes manually via MongoDB shell/explain.
        }
    }
}

