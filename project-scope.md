## Problem
I have started my health journey, and it is very hard to track and keep up my daily routine in Excel.

## Solution
Build a multi-user Habit Tracker web app that tracks daily routines, maintains streaks and awards badges.
An AI coach that suggests the best plan for each user is planned for a later phase (see Future Scope).

## Users and Roles
- **User:** manages their own habits, ticks them off, and sees their own streaks, badges and stats.
- **Admin:** has everything a User has, plus the Admin features below. The project owner is both Admin and User.

## Features

### Habits
- Users add, edit and delete their own habits at any time from **Settings**.
- **Deleting a habit archives it:** it is removed from the Today checklist and monthly grid, but its history is kept.
- Each habit has a name, an icon and a weekly schedule: the weekdays it should be done (e.g. Mon/Wed/Fri, or every day).
- **The schedule is the goal:** there is no separate "days per month" goal. A habit's monthly goal is all its scheduled days in that month.
- A habit is a simple **tick / untick** (done or not done). No numeric targets.

### Tracking
- **Today checklist:** shows only the habits scheduled for today, so the user can tick them off.
- **Monthly grid:** shows every habit against every day of the month. Days a habit isn't scheduled are shown as not applicable.
- **Past days:** users can tick or untick any past date. Future dates are blocked, by the server as well as the app.

### Streaks
*Same rules as the existing project (`src/lib/stats.ts`).*
- Each habit has a **current streak** and a **best streak**, both counted in consecutive ticked **calendar** days.
- **Decided:** every calendar day counts, including days a habit isn't scheduled. So only habits scheduled every day can build long streaks.
- **Current streak** counts back from today. If today isn't ticked yet, it counts from yesterday, so the streak doesn't break before the day is over.
- **Best streak** is the longest run of consecutive ticked days ever.
- Unticking a past day (or ticking one) recalculates both streaks right away.

### Badges
*Same rules as the existing project (`src/lib/stats.ts`), plus a celebration when a new badge is earned.*

**Habit badges** (earned per habit, based on its best streak):
- 3, 7, 14, 21, 30, 60 and 100 days

**General badges** (earned across all habits):
- **Total ticks:** the first tick, then further levels up to 500
- **Perfect Day:** every habit done on one day
- **Perfect Week:** 7 Perfect Days in a row
- **Perfect Month:** every habit is done on all of its scheduled days in a month

**Celebration:**
- The IDs of earned badges are saved in the user's settings (`seenBadges`). When a badge is earned that isn't on that list, a celebration pops up and the ID is added.
- On first run, badges that are already earned are recorded without a celebration.
- Once earned, a badge stays shown as earned on the Badges page, even if the user later unticks the days that earned it.

### Stats
- Progress charts and trends: completion % per habit (ticked days ÷ scheduled days), current and best streak, and weekly/monthly trends.

### Reminders and Settings
- A daily reminder time (browser notification).
- Light or dark theme.
- Export and import a backup file.

### Admin (Admin only)
- **User Management:** full control of users: view, add, edit, deactivate, delete, reset password and change role.
- **User Progress Dashboard:** view each user's progress (completion %, streaks, badges) and overall usage across users.

### Accounts and Data
- **Open sign-up:** anyone with the link can register.
- Users sign in, and their data is stored on the backend so it syncs across devices.
- Can be installed to the home screen as a PWA (needs HTTPS, which notifications also need).

## Tech Stack
- See `tech-stack.md`. React + TypeScript frontend, ASP.NET Core (.NET 10) backend, SQL Server, and database-session sign-in. Hosting is to be confirmed.

## Existing Project
- Built on the old project (`D:\Claude-Project\Habit Tracker`), copied into `web/` and `api/`. See `docs/old-project-review.md`.

## Open Questions
1. Hosting and email provider (see `tech-stack.md`).
2. UI libraries: keep the old project's plain CSS and hand-made charts, or switch to Tailwind + shadcn/ui and Recharts? (See `docs/old-project-review.md`.)

## Future Scope
- **AI coach:** suggests a personalised habit plan and adjusts goals based on progress. Deferred for now.
