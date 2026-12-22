# Old Project Review (Phase 0, task 1)

Source: `D:\Claude-Project\Habit Tracker\habit-tracker` (frontend) and `...\habitTracker-Backend` (API).
Both were copied into this repo as `web/` and `api/src/HabitTracker.Api/`, including their uncommitted changes.
Not copied: `node_modules`, build output, `.env.local` (secrets), the local SQLite database and IDE files.

## What the old project has

### Frontend (`web/`)
- React 19 + TypeScript + Vite 6. Plain CSS (`styles.css`), `react-icons`, the Outfit font.
- Screens: Today, Month, Stats, Badges, Settings, plus the Celebration pop-up.
- Hand-made SVG charts (`Donut.tsx`, `TrendChart.tsx`) and a hand-written service worker (`sw.ts`) for offline use.
- `lib/stats.ts`: streaks, Perfect Days, month stats and all badge rules.
- `lib/dates.ts`: date keys (`yyyy-mm-dd`), daylight-saving-safe day numbers, the 1–7 / 8–14 / … week split.
- `lib/files.ts`: JSON backup, monthly CSV export, calendar (`.ics`) reminder.
- `storage/`: a `Repository` interface with two implementations, IndexedDB (offline) and the HTTP API.
- Auth0 sign-in (`authConfig.ts`, `AuthGate.tsx`). Without Auth0 settings it falls back to IndexedDB.

### Backend (`api/src/HabitTracker.Api/`)
- ASP.NET Core minimal API on .NET 10, EF Core, SQL Server (with a SQLite fallback for machines without SQL Server).
- Auth0 JWT bearer authentication. Users live in Auth0; rows are keyed by the Auth0 `sub` claim.
- Tables: `Habits` (key `UserId + Id`, with `Goal` days per month), `Checks` (`UserId, HabitId, CheckDate`), `UserSettings` (settings stored as JSON).
- Endpoints: `GET/PUT /api/data`, `PUT /api/habits`, `DELETE /api/habits/{id}`, `PUT /api/checks/{habitId}/{date}`, `PUT /api/settings`.
- Good error handling: input validation, RFC 7807 problem responses, duplicate-key and foreign-key handling.

## What we keep
- The whole frontend UI and the `Repository` pattern.
- `stats.ts` and `dates.ts`: the streak and badge rules agreed in `project-scope.md` come from here. They are now covered by tests (`web/src/lib/stats.test.ts`).
- `files.ts` backup/CSV/calendar helpers, and the backup format (for importing old data).
- The backend structure: endpoint groups, validation, `ApiProblem`, `DbErrors`, the SQLite fallback for development.

## Gaps against the new scope

| Area | Old project | New scope | Phase |
|---|---|---|---|
| Sign-in | Auth0 (JWT) | ASP.NET Core Identity + database sessions | 1 |
| Users and roles | None (users live in Auth0) | Users table, Admin and User roles | 1, 6 |
| Habit schedule | Goal = days per month | Weekday schedule | 2 |
| Deleting a habit | Hard delete, history erased | Archive, history kept | 2 |
| Future dates | Blocked in the browser only | Must also be blocked by the API | 2 |
| Streaks and badges | Worked out in the browser only | Worked out on the backend (admin dashboard needs them) | 4 |
| Admin features | None | User Management, User Progress Dashboard | 6 |
| Reminders | In-app timer + calendar file | Web Push from the server | 7 |
| Tests | None | Vitest, xUnit, Playwright | 0 onwards |

## Decision needed: UI libraries
`tech-stack.md` lists Tailwind + shadcn/ui, TanStack Query, Recharts and `vite-plugin-pwa`.
The old frontend already does the same jobs with plain CSS, its own charts and its own service worker, and they work.
Recommendation: keep the old UI, styling and charts, add TanStack Query for server data (Phase 3), and keep the hand-written service worker unless push notifications need more (Phase 7).
Rewriting the UI in Tailwind + shadcn/ui would add work without new features.

## Changes made while bringing the code across (Phase 0)
- Updated the .NET packages from 10.0.0 to 10.0.16 and pinned `Microsoft.Bcl.Cryptography` 10.0.16, which clears known vulnerabilities in `Microsoft.OpenApi`, `System.Security.Cryptography.Pkcs` and `Microsoft.Bcl.Cryptography`. The `dotnet-ef` tool is set to 10.0.16 to match.
- Added an xUnit test project with tests for the existing input validation.
- Added ESLint, Prettier and Vitest to the frontend, with tests for the streak and badge rules.
- Reformatted both projects (line endings and style only; no behaviour change).
- Three React lint rules (`set-state-in-effect`, `refs`, `purity`) are warnings for now. The old code breaks them in `App.tsx`, `TodayView.tsx` and `MonthView.tsx`; fix them in Phase 3 and switch the rules back to errors.
