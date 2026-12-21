# Project Commands & Agent Rules

This file defines the standard commands, architecture rules, and conventions to follow when working on the **HR Management System** (`backend/` + `frontend/`).

---

## 1. Basic Commands

### Backend (`backend/` — C# .NET 11 ASP.NET Core MVC)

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

### Frontend (`frontend/` — React + TypeScript + Vite)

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
- **Type-check & production build**:
  ```powershell
  cd frontend
  npm run build
  ```
- **Lint (`oxlint`)**:
  ```powershell
  cd frontend
  npm run lint
  ```

---

## 3. Architecture & Coding Rules

### Backend (`backend/`)

- **MVC Structure**: Keep controllers in `Controllers/`, entities/DTOs/settings in `Models/`, Razor views in `Views/`, data access in `Data/HrDataStore.cs`, and auth/email helpers in `Services/`.
- **Database**: MongoDB (`HrManagementDb` at `mongodb://localhost:27017`). Do not revert to JSON file storage.
- **Secrets & `.env`**: Store `GmailSmtp__SenderEmail`, `GmailSmtp__AppPassword`, `MongoDb__*`, and `Auth__SigningKey` in `backend/.env` (see `backend/.env.example`). Never place SMTP or signing secrets in `frontend/.env`.
- **Authentication & RBAC**:
  - Passwords and OTPs must be hashed via `PasswordHasher` (PBKDF2 SHA-256).
  - Keep `[Authorize]` on all protected API controllers.
  - Keep `HR`-only `[Authorize(Roles = nameof(UserRole.HR))]` on `DepartmentsController`, `EmployeesController` (Create/Update/Delete), `AttendanceController` (manual Record/Delete), and `LeaveRequestsController` (Review).
  - Keep `POST /api/attendance/self` available for authenticated Employees to auto-record check-in/check-out.

### Frontend (`frontend/`)

- **Folder Structure**: Follow `src/components/{common,layout}`, `src/features/`, `src/pages/`, `src/routes/`, `src/hooks/`, `src/context/`, `src/store/`, `src/services/`, `src/utils/`, `src/types/`, `src/styles/`, and `src/config/`.
- **UI Components**:
  - Use custom `<Select>`, `<DatePicker>` (supports `mode="single"` and `mode="range"`), `<Modal>` (with `useModal()`), and `<Button>` from `src/components/common/`. Do not use native `<select>` or `<input type="date">`.
- **Theme & Styling**:
  - Use the muted dark/light theme CSS variables in `src/styles/variables.css`. Avoid bright/neon highlight colors or vivid gradients.
  - Keep custom thin scrollbars and `:-webkit-autofill` overrides intact in `src/styles/globals.css`.
- **TypeScript & React 19**:
  - Use `SubmitEvent<HTMLFormElement>` (never deprecated `FormEvent`) for form submit handlers.
  - Keep `ProtectedRoute` and role checks (`user?.role === 'HR'`) intact so unauthenticated users are redirected to `/login` and `Employee` users cannot access Departments or create/edit/delete Employees.
