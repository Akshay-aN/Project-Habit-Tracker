# Habit Tracker: Implementation Plan

Based on `project-scope.md` and `tech-stack.md`. Each phase ends with something working and testable.

## Phase 0: Foundations
1. ✅ Review the old project; list the UI and `stats.ts` logic to reuse. See `docs/old-project-review.md`.
2. ✅ Settle the blocking open questions: streaks on non-scheduled weekdays, Perfect Day/Week/Month with schedules, monthly goal, past-day limit, sign-up method. Decisions recorded in `project-scope.md`.
3. ✅ Set up the repo: `/web` (React + Vite + TS) and `/api` (ASP.NET Core .NET 10), with lint/format.
4. ✅ Add a GitHub Actions build-and-test pipeline for both projects.

## Phase 1: Backend foundation and sign-in (done)
5. ✅ Create the EF Core models and the first SQL Server migration: Identity tables, Sessions, Habits, HabitTicks, UserSettings. (PushSubscriptions moves to Phase 7, with reminders.)
6. ✅ Set up ASP.NET Core Identity with the Admin and User roles; seed the first admin account.
7. ✅ Build the database session store (`ITicketStore`), the secure cookie and a job that cleans up expired sessions.
8. ✅ Add the endpoints: register, sign in, sign out, sign out of all devices, current user; add CSRF protection.

## Phase 2: Habits and ticks API (done; see `docs/api.md`)
9. ✅ Habit endpoints: create, edit, list, archive (delete keeps the history), each with name, icon and weekday schedule.
10. ✅ Tick endpoints: tick or untick any past date (future dates blocked), and fetch a month of ticks.
11. ✅ Work out "today" in each user's time zone; add xUnit tests.

## Phase 3: Frontend core (done; kept the old UI, see tech-stack.md)
12. ✅ App shell: sign-in and register pages, session handling, light/dark theme, data from the API (old UI and tab navigation kept).
13. ✅ Today checklist: only the habits scheduled today; ticks show on screen instantly.
14. ✅ Monthly grid: habits × days, non-scheduled days greyed out, past days can be ticked.
15. ✅ Settings: add, edit and archive habits (icon picker, weekday picker).

## Phase 4: Streaks and badges (done)
16. ✅ Port the `stats.ts` streak rules to C#; write xUnit tests matching the old project's behaviour.
17. ✅ Add the badge rules: habit badges (3–100 days) and general badges (total ticks, Perfect Day/Week/Month).
18. ✅ Show streaks on the Today and grid screens; build the Badges page.
19. ✅ Celebration pop-up driven by `seenBadges`, with no pop-up on first run.

## Phase 5: Stats (done)
20. ✅ Stats endpoint: completion %, current and best streak, weekly and monthly trends.
21. ✅ Stats page with weekly and monthly trend charts (hand-made SVG, not Recharts; see tech-stack.md).

## Phase 6: Admin (done)
22. ✅ User Management: list, add, edit, deactivate (ends their sessions), delete, reset password, change role.
23. ✅ User Progress Dashboard: each user's progress and usage across all users.

## Phase 7: Reminders, PWA and data (done)
24. ✅ Reminder-time setting; Web Push subscription; background job that sends reminders in each user's time zone (a scheduled GitHub workflow keeps the free Azure plan awake for it).
25. ✅ Make the app installable with `vite-plugin-pwa` (manifest, icons, offline shell).
26. ✅ Export and import a backup file; the same Restore button takes the old project's export.

## Phase 8: Hardening and release
27. Playwright end-to-end tests of the main flows; accessibility and mobile checks.
28. ✅ Password reset by email (any SMTP provider) and changing the password in Settings. Final security review still to do.
29. ✅ Deploy on free tiers: web app on Vercel (forwards `/api` to Azure), API on Azure App Service F1 with a SQLite database file, GitHub Actions deploy workflow, one-way sync of the live data into LocalDB for local development, guide in docs/deploy-azure.md. Task 27 and the security review in 28 still to do.
