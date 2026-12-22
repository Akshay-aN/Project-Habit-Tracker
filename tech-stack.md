# Tech Stack

See `project-scope.md` for features and requirements.

## Summary

| Layer | Choice |
|---|---|
| Frontend | React + TypeScript, built with Vite |
| UI | The old project's plain CSS, hand-made SVG charts and react-icons (decided in Phase 3) |
| Server data | A small fetch client (`web/src/lib/api.ts`) behind the `Repository` interface |
| Charts | Hand-made SVG (Donut, TrendChart) |
| Installable app (PWA) | `vite-plugin-pwa` |
| Backend | ASP.NET Core Web API on .NET 10 (LTS) |
| Data access | Entity Framework Core |
| Database | SQL Server |
| Authentication | ASP.NET Core Identity + cookie sign-in with sessions stored in the database |
| Reminders | Web Push + a .NET background job |
| Testing | Vitest (frontend), xUnit (backend), Playwright (end-to-end) |
| CI/CD | GitHub Actions |
| Hosting | Azure free tier: App Service (F1, Linux) serving the API and web app, Azure SQL Database free offer |

## Frontend
- **React + TypeScript (Vite):** the old project's app, kept and extended.
- **UI (decided in Phase 3):** the old project's plain CSS, hand-made SVG charts and react-icons are kept instead of switching to Tailwind + shadcn/ui and Recharts. They already cover every screen; a rewrite would add work without new features.
- **Server data:** `web/src/lib/api.ts` (fetch with the session cookie and CSRF token) and `storage/apiRepository.ts` behind the `Repository` interface. Changes show on screen at once; if the server refuses one, the app reloads its data. TanStack Query was not needed: the app loads everything in one request.
- **Navigation:** tabs (Today, Month, Stats, Badges, Settings), as in the old app; no router.
- **Dev proxy:** Vite forwards `/api` to the API (http://localhost:5050), so the app and API share one origin.
- **Installable app:** the old hand-written service worker for now; `vite-plugin-pwa` is reconsidered in Phase 7 with push notifications.

## Backend
- **ASP.NET Core Web API on .NET 10:** long-term support until November 2028.
- **Entity Framework Core:** code-first models and migrations for SQL Server.
- **Streaks and badges are calculated on the backend.** The admin dashboard needs every user's progress, and users must not be able to award themselves badges. The `stats.ts` rules are ported to C#. The frontend may run the TypeScript version for instant feedback, but the backend is the source of truth.

## Database: SQL Server
- Accessed through EF Core (`Microsoft.EntityFrameworkCore.SqlServer`).
- Main tables:
  - **Users, Roles, UserRoles:** from ASP.NET Core Identity
  - **Sessions:** server-side sign-in sessions (see Authentication)
  - **Habits:** name, icon, weekday schedule, archived flag
  - **HabitTicks:** one row per habit per ticked date
  - **UserSettings:** reminder time, time zone, theme, `seenBadges`
  - **PushSubscriptions:** one per user device
- **Ticks are stored as calendar dates** (`date` type, e.g. `2026-12-22`), not timestamps. Each user's time zone is saved, so "today", streaks and reminder times are correct for them.
- **Deleting a habit sets its archived flag.** Its ticks are kept.

## Authentication: Database Sessions
- **ASP.NET Core Identity** manages users, password hashing, roles (`Admin`, `User`), lockout and password-reset tokens.
- **Cookie authentication with a database session store:**
  - On sign-in, a session row is written to the `Sessions` table in SQL Server. The browser gets only an opaque session ID in an `HttpOnly`, `Secure`, `SameSite=Lax` cookie.
  - Built with a custom `ITicketStore` backed by EF Core, plugged into `CookieAuthenticationOptions.SessionStore`.
  - Each request looks up the session in the database. Expired sessions are rejected and cleaned up by a background job.
  - Sliding expiration, e.g. 14 days, renewed while the user is active.
- **Why database sessions:** the server can end a session at any time. That supports the admin features:
  - **Deactivate user:** set the user as locked out and delete all their sessions, so they are signed out immediately.
  - **Change role:** delete their sessions so the new role applies at the next sign-in.
  - **Delete user:** remove the user and their sessions.
  - **Users can sign out of all devices.**
- **CSRF protection:** ASP.NET Core antiforgery tokens on requests that change data, alongside `SameSite` cookies.
- **Same origin:** serve the React app and the API from the same domain (e.g. the API serves the built frontend, or a reverse proxy routes `/api`). The cookie then works without cross-site settings.
- **Password reset** needs an email provider (to be confirmed).

## Reminders
- Web Push (VAPID keys) sends notifications to each subscribed device.
- A .NET background service sends each user's reminder at their chosen time in their time zone. (Hangfire can be added if jobs grow.)
- iPhone: notifications work only after the app is installed to the home screen (iOS 16.4 or later).

## Testing
- **Vitest:** frontend components and the TypeScript streak/badge rules.
- **xUnit:** backend services, especially the C# streak/badge rules, which must match the existing project's behaviour.
- **Playwright:** end-to-end flows such as sign-in, ticking habits and earning a badge.

## CI/CD
- **CI** (`.github/workflows/ci.yml`): lint, format check, tests and build for the web app and API on pull requests and pushes to `main`.
- **Deploy** (`.github/workflows/deploy.yml`): on every push to `main`, builds and tests, publishes the API with the built web app in `wwwroot`, deploys to Azure App Service with a publish profile, then checks `/api/health` and sign-in. EF Core migrations run when the API starts.

## Hosting (decided)
- **Azure App Service, Free F1 (Linux):** one app serves the API and the web app, so they share one address and HTTPS on `*.azurewebsites.net`, and the session cookie stays first-party.
- **Azure SQL Database free offer:** SQL Server as planned; set to auto-pause when the monthly allowance runs out, so it never charges. The API retries transient SQL errors while it wakes.
- Limits: the app sleeps when idle (slow first visit), 60 CPU minutes a day, no SLA, no HTTPS on a custom domain without a paid plan.
- Set-up guide: `docs/deploy-azure.md`.

## Migration from the Existing Project
- The old project's Export file feeds a one-time import endpoint, so existing history comes across.

## To Be Confirmed
- Email provider for password reset.
