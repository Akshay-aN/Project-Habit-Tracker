# Changelog

## 2026-12-24: 1.4.0, a reminder time for each habit

**Database:** one migration (`HabitReminders`) for each database. It only adds two columns to `Habits`, and runs by
itself when the API starts.

| Area | Change | Files |
|---|---|---|
| Reminders | Each habit can have its own reminder time. If it isn't ticked by then on one of its days, a notification names it. Habits due at the same moment share one. The daily reminder stays, and leaves out habits whose own time is still to come. | `Push/ReminderService.cs`, `Models/Habit.cs`, `Endpoints/HabitsEndpoints.cs` |
| Reminders | Different reminders no longer replace each other on a device that was off, and a reminder alerts again when an older one is still unread. | `Push/PushSender.cs`, `web/src/sw.ts` |
| Web | Reminders are on by default, for existing accounts too (except where the user seems to have turned them off). Each device still needs permission once, so a banner on the main screen asks for it. | `App.tsx`, `lib/reminders.ts` |
| Web | Time box for each habit in **Settings → My habits**. Backups include the times. | `SettingsView.tsx`, `lib/reminders.ts`, `App.tsx` |

## 2026-12-24: 1.3.0, password reset

**Before release:** add the `App__Url` and `Email__*` settings in Azure (docs/deploy-azure.md, step 9). Until then,
"Forgot password?" tells people to ask the admin. No database change.

| Area | Change | Files |
|---|---|---|
| Sign-in | "Forgot password?" emails a link for choosing a new password. It works once, for 1 hour, unlocks a locked account and signs out every device. The answer doesn't reveal whether an address has an account. | `Email/`, `Endpoints/AuthEndpoints.cs`, `AuthScreen.tsx`, `NewPasswordScreen.tsx`, `lib/resetLink.ts` |
| Settings | **Change password** under Account. This device stays signed in; the others are signed out. | `ChangePassword.tsx`, `SettingsView.tsx`, `Auth/DbTicketStore.cs` |
| API | New package: MailKit (SMTP). | `HabitTracker.Api.csproj` |

## 2026-12-24: 1.2.1, reminders at the right time

| Area | Change | Files |
|---|---|---|
| Reminders | Fixed: the live server refused time zones under their old names (Chrome in India reports `Asia/Calcutta`) and used UTC, so reminders came hours late and "today" changed at the wrong hour. Old names are now saved as the current ones. | `Domain/UserClock.cs`, `Endpoints/SettingsEndpoints.cs` |
| Hosting | Fixed: if the app was stopped during a database update, every later start waited forever and the site stayed down (503). A leftover lock is now removed after a minute. | `Data/SqliteSetup.cs`, `Program.cs` |

## 2026-12-24: 1.2.0, Phase 7: push reminders, installable app and backup import

**Database:** one migration (`PushReminders`) for each database. It only adds: a column on `Settings` and the
tables `PushDevices` and `VapidKeys`. It runs by itself when the API starts.

### Changes

| Area | Change | Files |
|---|---|---|
| Reminders | The server sends the daily reminder at each user's time in their time zone, if habits are still open, even when the app is closed. At most one a day; up to 3 hours late if the server was asleep. | `Push/`, `Domain/ReminderPlan.cs`, `Models/PushDevice.cs` |
| API | New `/api/push` routes: key, add or remove a device, test. Only the browser makers' push services are accepted, and device addresses are kept out of the log. | `Endpoints/PushEndpoints.cs`, `Program.cs` |
| Reminders | Signing out stops reminders on that browser; signing out everywhere, deactivation and a password reset stop them on all. A local copy of the live data never sends reminders. | `AuthEndpoints.cs`, `AdminEndpoints.cs`, `Data/CloudSync.cs`, `web/src/Root.tsx` |
| Hosting | A scheduled workflow visits the API every 15 minutes, because the free Azure plan sleeps when idle. | `.github/workflows/reminders.yml` |
| Web | App notifications use push. Where push isn't available, reminders show while the app is open, as before. | `web/src/lib/push.ts`, `App.tsx`, `SettingsView.tsx` |
| Web | The PWA is built with `vite-plugin-pwa`: every app file is saved on install, so the app opens offline after the first visit. | `web/vite.config.ts`, `web/src/sw.ts` |
| Web | Restore gives a clear message for a file that isn't a backup, and skips ticks of habits missing from the file instead of failing. | `web/src/storage/repository.ts` |
| Tests | 21 new API tests for reminders, including decrypting a sent message as a browser would. 153 pass. | `tests/.../ReminderTests.cs` |

## 2026-12-24: 1.1.0, in-app dialogs, signed-in user and version in the sidebar

Web app only: no API or database changes.

### Changes

| Area | Change | Files |
|---|---|---|
| Web | Browser pop-ups are replaced by an in-app dialog: delete habit, sign out everywhere, restore backup, the admin actions, and two error messages. | `components/ConfirmDialog.tsx`, `lib/useConfirm.tsx`, `App.tsx`, `SettingsView.tsx`, `AdminView.tsx` |
| Web | The signed-in user is always visible: initial, name and email in the sidebar, name in the phone top bar. Clicking it opens Settings. | `App.tsx`, `styles.css` |
| Web | The app version is shown beside Sign out (on phones, in Settings → Account). It comes from `version` in `web/package.json`; raise it for each release with `npm version minor --no-git-tag-version`. | `lib/version.ts`, `vite.config.ts` |
| Web | More space above the password hint in Admin → Add a user. | `styles.css` |

## 2026-12-23: Vercel + Azure with SQLite, and a one-way sync to LocalDB

**Hosting:** the web app is on Vercel, the API on Azure App Service Free F1, and the database is a SQLite
file on the App Service instead of Azure SQL. Locally the API uses SQL Server LocalDB and can copy the live
data into it on each start.

### Changes

| Area | Change | Files |
|---|---|---|
| Database | Production uses SQLite (`Database:Provider=Sqlite`), stored in `/home/data/habittracker.db` on Azure. The folder is created on start. | `Program.cs`, `Data/SqliteSetup.cs` |
| Database | SQLite now has its own migrations (`SqliteAppDb`, `Migrations/Sqlite/`) instead of building tables once with `EnsureCreated`, so later model changes reach production. Both databases now migrate on start. | `Data/AppDb.cs`, `Data/AppDbDesignTimeFactory.cs`, `Migrations/Sqlite/` |
| Database | A SQLite file made by the old `EnsureCreated` code is refused with a clear message instead of failing half way. | `Data/SqliteSetup.cs` |
| Database | Local runs use LocalDB again by default. | user secrets (`Database:Provider` removed) |
| API | New `GET /api/admin/export` (Admin only): every account and all data, password hashes included, for the sync. Never cached; each call is logged. Sessions and cookie keys are not exported. | `Endpoints/AdminEndpoints.cs`, `Data/CloudSync.cs` |
| Sync | One-way sync, live → local: when `Sync:From`, `Sync:Email` and `Sync:Password` are set and the API runs in Development, each start signs in to the live app as an admin, downloads the export and replaces all local data in one transaction, then signs out. If the live app can't be reached, the API starts with the local data unchanged. Local changes are never sent up. | `Data/CloudSync.cs`, `Program.cs` |
| Web | `web/vercel.json`: forwards `/api/*` to the Azure API (same-origin cookies, no CORS) and sends other paths to `index.html`. | `web/vercel.json` |
| Tests | 5 new tests: export is admin-only and not cached; sync copies accounts, passwords, roles, habits (including archived), ticks, settings, time zone and deactivation, and removes local-only data; the live session is signed out; clear errors for a wrong password or a non-admin; an old SQLite file is refused. 132 tests pass. | `tests/.../SyncTests.cs` |
| Docs | Deploy guide rewritten for Vercel + Azure + SQLite + sync; README, tech stack, plan, scope and API reference updated; export request added to the `.http` file. | `docs/deploy-azure.md`, `README.md`, `tech-stack.md`, `implementation-plan.md`, `project-scope.md`, `docs/api.md`, `api/HabitTracker.http` |
| Local machine | The LocalDB instance `MSSQLLocalDB` was broken (its system files pointed at a missing path) and was recreated. No user databases were in it. | — |

### Decisions

- **SQLite instead of Azure SQL:** for about 10 users a single file is enough, needs no separate service, and has no monthly limits or pause delays. It must stay on one server instance.
- **Not Redis:** sign-in, sessions and data rely on a relational database through EF Core and ASP.NET Identity; Redis would mean rewriting the data layer, and free Redis plans are small and can lose data.
- **One-way sync only:** two-way sync would need conflict handling. The live app is the real copy; LocalDB is a mirror and a backup.

### To roll it out (in this order)

1. Merge `develop` into `main` so the new code deploys while Azure still uses Azure SQL.
2. Azure → Web App → Environment variables: add `Database__Provider` = `Sqlite` and
   `ConnectionStrings__Sqlite` = `Data Source=/home/data/habittracker.db`; remove the `Default` connection string.
   The app restarts with an empty database; the admin is recreated from `Admin__Email` / `Admin__Password`.
3. Vercel: Root Directory `web`, production branch `main`.
4. Local: set `Sync:From`, `Sync:Email`, `Sync:Password` in user secrets (`docs/deploy-azure.md`, step 7).
5. When everything works, delete the Azure SQL database and server.

### Model changes from now on

Each model change needs a migration for both databases:

```
dotnet ef migrations add <Name> --context AppDb
dotnet ef migrations add <Name> --context SqliteAppDb --output-dir Migrations/Sqlite
```
