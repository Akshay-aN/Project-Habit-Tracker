# Habit Tracker

A multi-user habit tracker: a daily Today checklist, a monthly grid, streaks, badges, stats and reminders.

- Scope: [project-scope.md](project-scope.md)
- Tech stack: [tech-stack.md](tech-stack.md)
- Plan: [implementation-plan.md](implementation-plan.md)
- Notes on the old project: [docs/old-project-review.md](docs/old-project-review.md)
- API reference: [docs/api.md](docs/api.md)
- Changes: [CHANGELOG.md](CHANGELOG.md)

## Layout

```
web/   React + TypeScript + Vite frontend (installable PWA)
api/   ASP.NET Core (.NET 10) backend
  src/HabitTracker.Api/          the Web API
  tests/HabitTracker.Api.Tests/  xUnit tests
.github/workflows/ci.yml         build, lint and test on every push and pull request
.github/workflows/reminders.yml  keeps the API awake to send reminders
```

## Requirements
- Node.js 24 or later
- .NET SDK 10
- SQL Server LocalDB (comes with Visual Studio). Without it, the API can use a local SQLite file:
  `dotnet user-secrets set "Database:Provider" "Sqlite" --project api/src/HabitTracker.Api`

## Frontend

```
cd web
npm ci
npm run dev           # dev server at http://localhost:5173 (start the API first; /api is proxied to it)
npm test              # Vitest
npm run lint          # ESLint
npm run format        # Prettier
npm run build         # type-check and build to dist/
```

## Backend

```
cd api
dotnet build HabitTracker.slnx
dotnet test HabitTracker.slnx
dotnet format HabitTracker.slnx
dotnet run --project src/HabitTracker.Api
```

Sign-in uses ASP.NET Core Identity with sessions stored in the database (no external service).
To create your admin account, set these once before starting the API:

```
cd api
dotnet user-secrets set "Admin:Email" "you@example.com" --project src/HabitTracker.Api
dotnet user-secrets set "Admin:Password" "<a strong password>" --project src/HabitTracker.Api
```

The admin is created (or, if that email already has an account, given the Admin role) the next time the API starts. Sign in with it and an **Admin** tab appears in the app, with User Management and the User Progress Dashboard.

To copy the live data into your local database each time the API starts (one way, live → local),
set `Sync:From`, `Sync:Email` and `Sync:Password`: see [docs/deploy-azure.md](docs/deploy-azure.md), step 7.

Changing a model needs a migration for each database:

```
cd api/src/HabitTracker.Api
dotnet ef migrations add <Name> --context AppDb
dotnet ef migrations add <Name> --context SqliteAppDb --output-dir Migrations/Sqlite
```

The API runs at http://localhost:5050. Try it by hand with `api/HabitTracker.http` (see [docs/api.md](docs/api.md)).

## Deploying

The web app runs on Vercel and the API on the Azure free tier (App Service F1 with a SQLite database file);
both deploy when `main` changes. One-time set-up: [docs/deploy-azure.md](docs/deploy-azure.md).
