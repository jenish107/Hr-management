# PeoplePulse Enterprise HRMS — User Manual

## Getting Started (All Roles)
1. Open the web app at `http://localhost:5173` (or your production domain).
2. **Sign Up**: Enter your Full Name, Email, and Password (minimum 8 characters). All public accounts are created with the **Employee** role. Complete verification using the 6-digit OTP sent to your email.
3. **Sign In**: Enter your Email and Password, then enter the 6-digit OTP sent via Gmail SMTP.
4. **Theme Toggle**: Switch between Dark and Light modes using the top-right toggle button.
5. **Sign Out**: Click **Sign Out** in the top bar to revoke your refresh token cleanly.

---

## 1. Employee Guide
- **Dashboard**: View your personal attendance summary, recent leave requests, and linked employee profile.
- **Employees (`/employees/:id`)**: View your own profile across all 9 tabs (`Personal Information`, `Employment`, `Attendance`, `Leave`, `Payroll`, `Performance`, `Documents`, `Assets`, `Activity History`).
- **Attendance (`/attendance`)**:
  - Choose **Web Check-In**, **GPS Geofence Check-In**, or **Remote Work**.
  - GPS permission is requested only once when you choose GPS check-in/out.
  - Use **Start Break / End Break** during an active check-in.
  - Submit an **Attendance Correction** request if a timestamp needs HR/manager review.
- **Leave Management (`/leaves`)**: Check **My Balances**, apply for full-day or half-day leave, cancel pending requests, and view **Holidays**.
- **Payroll (`/payroll`)**: Open **My Payslips** and click **Print / PDF** to export your payslip.
- **Performance, Training, Assets, Expenses, Notifications & Documents**: Track personal goals, enroll in training, submit expense claims, read notifications, and upload/download permitted personal documents.

---

## 2. Team Leader Guide
Includes all **Employee** features, plus:
- Scoped visibility into your team/department for **Employees**, **Attendance**, and **Leaves**.
- First-level approval rights for **Attendance Corrections** and **Leave Requests** within your workflow step.
- View team **Performance** goals and reviews.

---

## 3. Manager Guide
Includes all **Team Leader** features, plus:
- View **Departments** and department-scoped employees, attendance, leaves, and expenses.
- Second-level approval rights in sequential **Approval Workflows**.
- Create **Performance Reviews** for scoped team members.

---

## 4. Admin / HR Guide
Includes company-wide HR operations:
- **Employees**: Create, edit, archive (soft-delete), manage **Designations**, assign managers/team leaders, execute **Lifecycle Actions** (Confirm, Resign, Terminate, Reactivate), and **Export CSV** (with salary included).
- **Departments**: Create, update, and remove empty departments.
- **Attendance**: Configure **Shifts** (standard, flexible, overnight) and **Office Locations** (coordinates, geofence radius, accuracy threshold), record manual attendance, approve corrections, and export CSV reports.
- **Leaves & Workflows**: Manage **Holidays**, approve/reject leave requests, and inspect configured workflows.
- **International Payroll**: Configure **Country Rules** and **Exchange Rates**, generate batch multi-country **Payroll Runs**, and finalize/approve runs (finalized runs become immutable).
- **Recruitment, Training, Assets & Expenses**: Manage job openings & candidate pipeline, training programs, asset inventory/assignments, and expense approvals.
- **Access Control & Audit Logs**: View user accounts, update non-SuperAdmin roles/activation status, review the **Audit Logs**, and configure **Company Settings**.

---

## 5. Super Admin Guide
Includes **Admin / HR** capabilities plus unrestricted platform control:
- Assign or revoke the **Super Admin** role.
- Customize permissions for any non-SuperAdmin role in **Access Control → Roles & Permissions**.
- Full access to **Company Settings**, **Audit Logs**, **HR Analytics**, and all approval workflow overrides.

