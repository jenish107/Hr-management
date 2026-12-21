# PeoplePulse Enterprise HRMS — Deployment & Operations Guide

## 1. Prerequisites
- **.NET 11 SDK / Runtime** (`net11.0`)
- **Node.js 20+** (for building the React/Vite frontend)
- **MongoDB 7+** (standalone or replica set; replica set recommended for high availability)
- **SMTP Credentials** (e.g., Gmail App Password) for OTP email delivery
- **Reverse Proxy with TLS/HTTPS** (Nginx, Caddy, IIS, or cloud load balancer)

---

## 2. Environment Configuration

### Backend (`backend/.env` — never commit real secrets)
```env
MongoDb__ConnectionString=mongodb://USER:PASSWORD@HOST:27017/?authSource=admin
MongoDb__DatabaseName=HrManagementDb

GmailSmtp__Host=smtp.gmail.com
GmailSmtp__Port=587
GmailSmtp__SenderEmail=noreply@yourcompany.com
GmailSmtp__AppPassword=REPLACE_WITH_APP_PASSWORD
GmailSmtp__SenderName=PeoplePulse HR

# Generate a cryptographically random secret (>= 32 chars)
Auth__SigningKey=REPLACE_WITH_64_CHAR_RANDOM_SECRET
Auth__Issuer=PeoplePulseHR
Auth__Audience=PeoplePulseHR.Client
Auth__AccessTokenExpirationMinutes=60
Auth__RefreshTokenExpirationDays=14

# Explicit production frontend origin(s)
Cors__AllowedOrigins__0=https://hr.yourcompany.com
```

### Frontend (`frontend/.env`)
```env
VITE_API_BASE_URL=https://api-hr.yourcompany.com
VITE_APP_NAME=PeoplePulse HR
```

---

## 3. Build & Run Commands
### Backend
```powershell
cd backend
dotnet restore
dotnet publish -c Release -o ./publish
dotnet ./publish/HrManagement.Backend.dll --urls "http://127.0.0.1:5065"
```
Place the backend behind HTTPS reverse proxy forwarding `/api` to `http://127.0.0.1:5065`.

### Frontend
```powershell
cd frontend
npm ci
npm run build
npm run lint
```
Serve `frontend/dist/` via Nginx, Caddy, or CDN with SPA fallback (`try_files $uri /index.html`).

---

## 4. Database Backup, Restore & Index Verification
- **Backup** (schedule daily via cron/Task Scheduler):
  ```bash
  mongodump --uri="$MONGO_URI" --db=HrManagementDb --archive=/backups/hrms-$(date +%F).gz --gzip
  ```
- **Restore**:
  ```bash
  mongorestore --uri="$MONGO_URI" --archive=/backups/hrms-YYYY-MM-DD.gz --gzip --drop
  ```
- **Document Storage Backup**: also back up `backend/App_Data/documents/` alongside MongoDB so document metadata checksums stay in sync with stored files.
- **Indexes**: automatically ensured at backend startup (`EnsureIndexes()`). Verify with `db.<collection>.getIndexes()` after initial production migration.

---

## 5. Pre-Production Operational Checklist
1. **Security**: Replace default `Auth__SigningKey` in `appsettings.json` with environment secret; enforce HTTPS & HSTS; restrict MongoDB network access; test JWT rotation, logout revocation, and `.exe`/oversized file upload rejection.
2. **Database**: Test full backup-and-restore into a staging database; verify unique indexes on `users.Email`, `employees.Email`, `employees.EmployeeCode`, `attendance_records(EmployeeId, Date)`, `payroll_runs(PeriodCode, PayFrequency)`, and `assets.SerialNumber`.
3. **Payroll Verification**: Independently verify country tax brackets in `payroll_rules` and live FX rates in `exchange_rates` with your finance/tax advisor before approving the first production run.
4. **Performance & Load**: Run k6/Artillery load tests against `/api/employees`, `/api/attendance/check-in`, and `/api/payroll/runs` using realistic employee counts.
5. **Monitoring & Recovery**: Ship structured ASP.NET Core logs to a central collector, configure uptime probes, alert on `5xx` spikes and `auth.token.reuse_detected` audit events, and test graceful restart recovery after a MongoDB or backend interruption.

