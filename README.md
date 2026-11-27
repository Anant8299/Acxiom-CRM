# AcxiomCRM

A role-based CRM for a sales team: leads, customers, opportunities, follow-ups and activities, with a sales pipeline, dashboards, reports, a REST API and a full audit trail.

Built with ASP.NET Core 8 MVC, ASP.NET Core Identity, Entity Framework Core (SQLite), Bootstrap 5 and Chart.js.

## Features
- Login, Register, Logout with Identity password hashing, password policy, account lockout and login rate limiting
- Three roles (Admin, Manager, Sales Executive) with server-side role and record-level authorization
- Customer, Lead, Opportunity, Follow-Up and Activity management with search, filters, sorting and pagination
- Lead status workflow and lead conversion to customer/opportunity
- Opportunity pipeline board with weighted pipeline (Amount × Probability / 100)
- Dashboard with KPI cards and Chart.js charts, scoped to the logged-in user
- User and role administration (activate/deactivate, unlock, reset password)
- Append-only audit log with old/new values and IP address
- REST API with DTOs, validation and Swagger docs
- Reports: customer, lead, follow-up, opportunity, pipeline, conversion, user activity, audit

## Project structure
```
Controllers/      MVC controllers
Controllers/Api/  REST API controllers
Models/           Entities and enums
Data/             DbContext, migrations, seed data
Services/         Business rules, scoping, audit
ViewModels/       MVC form/list models with validation
DTOs/             API request/response models
Validation/       Custom validation attributes
Views/            Razor views
```

## Run locally
Requirements: .NET 8 SDK.

```bash
git clone <repo-url>
cd AcxiomCRM
cp .env.example .env          # Windows: copy .env.example .env
dotnet tool install --global dotnet-ef   # only needed to add new migrations
dotnet run
```
On first run the app applies migrations, creates `acxiomcrm.db` and seeds roles, users and sample data. Open the URL shown in the console.

Swagger: `/swagger` (Development only).

## Test accounts
Password for all: the value of `Seed__DefaultPassword` in `.env` (default `Acxiom@123`).

| Email | Role | Notes |
|---|---|---|
| admin@acxiomcrm.local | Admin | Everything |
| manager@acxiomcrm.local | Manager | Team = sales1, sales2 |
| sales1@acxiomcrm.local | Sales Executive | Reports to manager |
| sales2@acxiomcrm.local | Sales Executive | Reports to manager |
| sales3@acxiomcrm.local | Sales Executive | No manager (outside manager's team) |

Newly registered users get the Sales Executive role.

## Security notes
- Passwords are hashed by ASP.NET Core Identity; no plain-text passwords are stored or logged.
- Policy: min 8 characters with upper, lower, digit and special character. Lockout after 5 failed attempts for 15 minutes.
- Anti-forgery tokens on all MVC POST forms; HttpOnly, SameSite=Strict auth cookie.
- All data access goes through EF Core LINQ (parameterized).
- Secrets come from environment variables / `.env`, which is git-ignored.

## Switching to SQL Server
Add `Microsoft.EntityFrameworkCore.SqlServer`, replace `UseSqlite` with `UseSqlServer` in `Program.cs`, set `ConnectionStrings__DefaultConnection` in `.env`, delete `Migrations/` and run `dotnet ef migrations add InitialCreate`.
