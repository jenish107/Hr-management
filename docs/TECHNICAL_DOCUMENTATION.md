# PeoplePulse Enterprise HRMS — Technical Documentation

## 1. Architecture Overview
PeoplePulse is a **single-company** Advanced Enterprise HRMS built on an existing **React 19 + TypeScript + Vite 8** frontend and **C# ASP.NET Core (`net11.0`) Web API** backend backed by **MongoDB (`HrManagementDb`)**.

- **Backend**: `http://localhost:5065` (dev)
  - Entry point: `backend/Program.cs`
  - Authentication: Standard 3-part **HS256 JWT** access tokens + SHA-256 hashed **refresh-token rotation** with family-wide reuse detection (`backend/Services/TokenService.cs`)
  - Authorization: Policy-based permission handler (`[HasPermission("...")]`) with 5 roles and 32 granular permissions (`backend/Authorization/PermissionAuthorization.cs`)
  - Middleware: `GlobalExceptionMiddleware`, `SecurityHeadersMiddleware`, ASP.NET Core Rate Limiting (`"AuthStrict"` policy: `15 req/min/IP`)
- **Frontend**: `http://localhost:5173` (dev, proxies `/api` to `http://localhost:5065`)
  - React Context (`AuthContext`, `ThemeContext`, `HrDataContext`)
  - Auto-refresh fetch client (`frontend/src/services/api.ts`)
  - Permission-gated routing (`ProtectedRoute`) and sidebar navigation (`navItems.ts`)
  - Muted dark/light theme system (`frontend/src/styles/variables.css`)

## 2. MongoDB Collections & Integer `_id` Convention
All collections preserve sequential **integer `_id`** values allocated atomically via the `counters` collection (`FindOneAndUpdate` + `Inc`). Bulk operations (such as payroll generation) reserve contiguous blocks via `AllocateIdBlock(sequenceName, count)`.

| Collection | Module | Key Indexes |
|---|---|---|
| `counters` | Core | `_id` (sequence name) |
| `users` | Auth / RBAC | `ux_users_email` (unique) |
| `otp_codes` | Auth | `ttl_otps_expires` (TTL) |
| `refresh_tokens` | Auth | `ux_refresh_token_hash` (unique), `ix_refresh_user_family`, `ttl_refresh_expires` (TTL) |
| `roles`, `permissions` | RBAC | `ux_roles_code` (unique), `ux_permissions_key` (unique) |
| `audit_logs` | Security | `ix_audit_timestamp`, `ix_audit_module_action` |
| `company_settings` | Settings | `_id = 1` (single company) |
| `departments` | Org | `ux_departments_code` (unique) |
| `designations` | Org | `ux_designations_code` (unique) |
| `employees` | Employees | `ux_employees_email` (unique), `ux_employees_code` (unique), `ix_employees_dept_status`, `ix_employees_manager`, `ix_employees_tl`, `ix_employees_designation` |
| `employee_history` | Employees | `ix_emp_history_emp_ts` |
| `attendance_records` | Attendance | `ux_attendance_emp_date` (unique) |
| `office_locations` | Attendance | `_id` |
| `shifts` | Attendance | `ux_shifts_code` (unique) |
| `attendance_correction_requests` | Attendance | `ix_attendance_corr_emp_status` |
| `leave_types`, `leave_balances`, `holidays`, `leave_requests` | Leaves | `ux_leave_types_code` (unique), `ux_leave_bal_emp_type_year` (unique), `ix_leaves_emp_status_created` |
| `approval_workflows`, `approval_workflow_steps`, `approval_instances`, `approval_actions` | Workflow Engine | `ix_wf_steps_wf_order`, `ix_wf_instances_mod_entity`, `ix_wf_actions_instance` |
| `payroll_rules`, `exchange_rates`, `salary_structures`, `payroll_runs`, `payroll_items` | Payroll | `ux_payroll_run_period_freq` (unique), `ux_payroll_item_run_emp` (unique), `ix_salary_struct_emp_active` |
| `goals`, `performance_reviews` | Performance | `_id` |
| `job_openings`, `candidates`, `interviews` | Recruitment | `_id` |
| `training_programs`, `training_enrollments` | Training | `ux_training_prog_emp` (unique) |
| `assets`, `asset_assignments` | Assets | `ux_assets_serial` (unique) |
| `expense_claims` | Expenses | `_id` |
| `notifications`, `announcements` | Notifications | `ix_notif_user_created` |
| `documents` | Documents | `ix_docs_emp_cat` |

## 3. Roles & Permission Matrix
| Role (`UserRole` enum) | Display Name | Hierarchy | Scope |
|---|---|---|---|
| `SuperAdmin` | Super Admin | 100 | Full platform access (cannot be restricted) |
| `HR` | Admin / HR | 80 | Company-wide HR, settings, payroll, RBAC user management |
| `Manager` | Manager | 60 | Department/team oversight & approvals |
| `TeamLeader` | Team Leader | 40 | Team-scoped visibility & first-level approvals |
| `Employee` | Employee | 10 | Self-service personal records only |

Public registration (`POST /api/auth/signup`) **always** assigns `Employee` and rejects any payload containing `role`, `roleId`, `permissions`, `isActive`, or `isVerified` with `HTTP 400 FORBIDDEN_SIGNUP_FIELD`.

## 4. Core REST API Summary
- **Auth**: `POST /api/auth/{signup,login,verify-otp,resend-otp,refresh,logout}`, `GET /api/auth/me`
- **RBAC / Admin**: `GET /api/roles`, `GET /api/roles/permissions`, `PUT /api/roles/{id}/permissions`, `GET /api/users`, `PATCH /api/users/{id}/{role,status}`, `GET /api/audit-logs`, `GET/PUT /api/settings/company`
- **Org & Employees**: `api/departments`, `api/designations`, `api/employees` (`GET /export`, `GET /{id}/history`, `POST /{id}/lifecycle`)
- **Attendance**: `api/attendance` (`POST /check-in`, `POST /check-out`, `POST /breaks/{start,end}`, `POST /self`, `GET /export`, `/offices`, `/shifts`, `/corrections`, `PATCH /corrections/{id}/review`)
- **Workflow & Leaves**: `api/workflows` (`POST /instances/{id}/action`), `api/leaves` (`POST /apply`, `POST /{id}/cancel`, `PATCH /{id}/review`, `/types`, `/balances`, `/holidays`)
- **Payroll**: `api/payroll` (`/rules`, `/exchange-rates`, `/salary-structures`, `/runs`, `GET /runs/{id}/items`, `PATCH /runs/{id}/review`, `GET /my-payslips`, `GET /items/{id}/payslip`)
- **Enterprise Modules**: `api/performance`, `api/recruitment`, `api/training`, `api/assets`, `api/expenses`
- **Platform**: `api/notifications`, `api/documents` (`POST /upload`, `GET /{id}/download`, `PATCH /{id}/verify`), `api/analytics/overview`

## 5. Key Architectural Safeguards
- **Atomic concurrency**: MongoDB `FindOneAndUpdate` preconditions guard check-outs, correction reviews, leave approvals, workflow actions, payroll finalization, asset assignments, and expense reviews.
- **Immutable snapshots**: `approval_instances` snapshot workflow steps at creation; `payroll_items` snapshot FX rate, rate date/source, and country tax rule version.
- **Secure document storage**: files are stored outside `wwwroot` under `backend/App_Data/documents/` with GUID filenames, extension allowlist, 10 MB size cap, SHA-256 checksums, and RBAC download checks.

