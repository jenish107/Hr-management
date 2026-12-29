# PeoplePulse HR - Laravel backend

This folder contains the Laravel 12 replacement backend for the existing ASP.NET Core API. The React/Vite app remains in `../frontend`. The original `../backend` C# project is retained and is not modified by the migration.

The Laravel installation starts with a **new, empty MySQL database**. Existing MongoDB documents, users, and passwords are not imported. Users must register again, and passwords are stored using Laravel's password hashing.

## Requirements

- PHP 8.2 or newer with `pdo_mysql`, `openssl`, `mbstring`, `fileinfo`, and `tokenizer`
- Composer
- MySQL 8.0 or newer
- Node.js and npm for the React frontend

## Configure and run on Windows PowerShell

Open PowerShell in the repository root, then:

```powershell
Set-Location .\Backend-Laravel
composer install
Copy-Item .env.example .env
```

Create a new, empty MySQL database (the `mysql` client must be installed and on `PATH`):

```powershell
mysql -u root -p -e "CREATE DATABASE peoplepulse_hr_laravel CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;"
```

Edit `Backend-Laravel\.env` locally and set `DB_CONNECTION=mysql`, `DB_HOST`, `DB_PORT`, `DB_DATABASE`, `DB_USERNAME`, and `DB_PASSWORD` for your MySQL installation. Do not put database credentials, SMTP passwords, or application keys in the frontend `.env` or commit them.

Set `MAIL_MAILER`, `MAIL_HOST`, `MAIL_PORT`, `MAIL_USERNAME`, `MAIL_PASSWORD`, `MAIL_ENCRYPTION`, and `MAIL_FROM_ADDRESS` in the backend `.env` to your SMTP provider so email OTP verification can send messages. Keep the SMTP credentials private.

Then initialize the database and start the API:

```powershell
php artisan key:generate
php artisan migrate --seed
php artisan serve --host=127.0.0.1 --port=8000
```

The migrations create a fresh relational schema; the seeders add clean-install role/permission and HR defaults only. They do not create demo employees or import MongoDB data.

## Verify the backend

In another PowerShell window:

```powershell
Set-Location .\Backend-Laravel
php artisan test
php artisan route:list --path=api
```

The feature tests use an in-memory SQLite database. To validate the actual MySQL connection, run `php artisan migrate:status` after setting the local backend `.env`.

## Run the React frontend

In another PowerShell window:

```powershell
Set-Location .\frontend
npm install
npm run dev
```

Use the local Vite URL printed in the terminal. With `VITE_API_BASE_URL` empty, the Vite `/api` proxy forwards API calls to the Laravel server on port `8000`.

## Fresh-install behavior

- There is no MongoDB-to-MySQL data import. The old MongoDB database is not changed.
- Existing ASP.NET Core files remain under `backend/` and can still be run separately.
- New accounts must be created through the API. OTP registration requires working SMTP settings.
- The Laravel API uses bearer tokens issued by Sanctum; do not share access or refresh tokens.
