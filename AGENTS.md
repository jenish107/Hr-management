# Project Commands & Agent Rules

This file defines the standard commands, architecture rules, and conventions to follow when working on the **HR Management System** (**PeoplePulse HR**, `backend/` + `frontend/`).

---

## 1. Project Overview & Tech Stack

- **Backend (`backend/`)**: C# .NET 11 (`net11.0`) ASP.NET Core MVC & REST API (`http://localhost:5065`)
  - Database: MongoDB (`MongoDB.Driver` 3.14.1, database `HrManagementDb`)
  - Auth: Custom HMAC Bearer token handler (`TokenService` / `BearerTokenAuthenticationHandler`), PBKDF2 SHA-256 (`PasswordHasher`), and Gmail SMTP OTP verification (`EmailOtpService`)
- **Frontend (`frontend/`)**: React 19 (`react` 19.3) + TypeScript (`~7.0`) + Vite 8 (`http://localhost:5173`)
  - Routing: `react-router-dom` 7
  - Icons: `lucide-react`
  - Linter: `oxlint`
  - Dev proxy: `/api` is proxied to `http://localhost:5065` via `vite.config.ts`

---

## 2. Basic Commands

### Backend (`backend/`)

- **Run server** (`http://localhost:5065`):
  ```powershell
  cd backend
  dotnet run
  ```
- **Build**:
  ```powershell
  dotnet build "backend/HrManagement.Backend.csproj" --no-restore
  ```
- **Restore packages** (if needed):
  ```powershell
  dotnet restore "backend/HrManagement.Backend.csproj"
  ```

### Frontend (`frontend/`)

- **Install dependencies**:
  ```powershell
  cd frontend
  npm install
  ```
- **Run dev server** (`http://localhost:5173`, proxies `/api` to `http://localhost:5065`):
  ```powershell
  cd frontend
  npm run dev
  ```
- **Type-check & production build** (`tsc -b && vite build`):
  ```powershell
  cd frontend
  npm run build
  ```
- **Lint (`oxlint`)**:
  ```powershell
  cd frontend
  npm run lint
  ```
- **Preview production build**:
  ```powershell
  cd frontend
  npm run preview
  ```

---

## 3. Architecture & Coding Rules

### Backend (`backend/`)

- **MVC Structure**:
  - `Controllers/`: `AuthController`, `DashboardController`, `DepartmentsController`, `EmployeesController`, `AttendanceController`, `LeaveRequestsController` (`api/leaves`), `HomeController`
  - `Models/`: Entities, DTOs, and settings (`AttendanceRecord`, `AuthModels`, `DashboardSummary`, `Department`, `Employee`, `LeaveRequest`, `GmailSmtpSettings`, `MongoDbSettings`, `ErrorViewModel`)
  - `Data/HrDataStore.cs`: MongoDB data access layer
  - `Services/`: `EmailOtpService.cs`, `PasswordHasher.cs`, `TokenService.cs`
  - `Views/`: Razor views (`Home`, `Shared`)
- **Database**: MongoDB (`HrManagementDb` at `mongodb://localhost:27017`). Do not revert to JSON file storage.
- **Secrets & `.env`**:
  - Store `MongoDb__*`, `GmailSmtp__*`, and `Auth__*` (`Auth__SigningKey`, `Auth__TokenExpirationHours`) in `backend/.env` (see `backend/.env.example`).
  - Store only public client config (`VITE_API_BASE_URL`, `VITE_APP_NAME`) in `frontend/.env` (see `frontend/.env.example`). Never place SMTP or signing secrets in `frontend/.env`.
- **Authentication & RBAC**:
  - Passwords and OTPs must be hashed via `PasswordHasher` (PBKDF2 SHA-256).
  - Keep `[AllowAnonymous]` only on public auth endpoints (`POST /api/auth/signup`, `login`, `verify-otp`, `resend-otp`) and `[Authorize]` on `GET /api/auth/me` and all protected API controllers (`DashboardController`, `EmployeesController`, `AttendanceController`, `LeaveRequestsController`).
  - Keep `HR`-only `[Authorize(Roles = nameof(UserRole.HR))]` on:
    - `DepartmentsController` (entire controller)
    - `EmployeesController` (`POST`, `PUT`, `DELETE`)
    - `AttendanceController` (`POST /api/attendance`, `DELETE /api/attendance/{id}`)
    - `LeaveRequestsController` (`PATCH /api/leaves/{id}/review`)
  - Keep `POST /api/attendance/self` available for authenticated Employees to auto-record check-in/check-out.
- **CORS**: `FrontendPolicy` in `Program.cs` allows `http://localhost:5173`, `http://127.0.0.1:5173`, and `http://localhost:3000`.

### Frontend (`frontend/`)

- **Folder Structure**:
  - `src/components/{common,layout}`: Shared UI primitives and layout shells
  - `src/features/`: Feature modules (`attendance`, `auth`, `dashboard`, `departments`, `employees`, `leaves`)
  - `src/pages/`: Route pages (`Attendance`, `Dashboard`, `Departments`, `Employees`, `Leaves`, `Login`, `NotFound`)
  - `src/routes/`: `AppRoutes.tsx`, `ProtectedRoute.tsx`
  - `src/hooks/`, `src/context/`, `src/store/`, `src/services/`, `src/utils/`, `src/types/`, `src/styles/`, `src/config/`
- **UI Components**:
  - Use custom components from `src/components/common/`: `<Button>`, `<DatePicker>` (supports `mode="single"` and `mode="range"`), `<Modal>` (with `useModal()`), `<Select>`, `<StatCard>`, and `<StatusBadge>`.
  - Do not use native `<select>` or `<input type="date">`.
- **Theme & Styling**:
  - Use the muted dark/light theme CSS variables in `src/styles/variables.css`. Avoid bright/neon highlight colors or vivid gradients.
  - Keep custom thin scrollbars and `:-webkit-autofill` overrides intact in `src/styles/globals.css`.
- **TypeScript & React 19**:
  - Use `SubmitEvent<HTMLFormElement>` (never deprecated `FormEvent`) for form submit handlers.
  - Keep `ProtectedRoute` and role checks (`user?.role === 'HR'`) intact so unauthenticated users are redirected to `/login` and `Employee` users cannot access `/departments` or create/edit/delete Employees.
