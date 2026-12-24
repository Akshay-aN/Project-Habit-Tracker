# API Reference

All endpoints are under `/api`. Apart from `/api/auth/csrf`, `/register`, `/login`, `/logout`, `/forgot-password` and `/reset-password`, they need a signed-in user (otherwise `401`).
Try them by hand with [`api/HabitTracker.http`](../api/HabitTracker.http). Errors use RFC 7807 problem details:
`{ "status": 400, "title": "...", "error": "...", "errors": { "field": ["..."] } }`.

Dates are `yyyy-MM-dd`. Weekdays are numbers: `0` = Sunday … `6` = Saturday (same as JavaScript's `Date.getDay()`).

## Sign-in

Signing in sets an `ht_session` cookie (HttpOnly, SameSite=Lax, Secure in production). It holds only an encrypted
session key; the session itself is a row in the `Sessions` table, so the server can end it at any time.
Sessions last 14 days and are renewed while you use the app. Send requests with `credentials: 'include'`.

**CSRF:** every POST, PUT, PATCH or DELETE under `/api` must send a token in the `X-CSRF-TOKEN` header, or it gets `400`.
Get one from `GET /auth/csrf` before signing in. Register and login return a new one (`csrfToken`); use that from then on.
After signing out, get a new one from `GET /auth/csrf`.

| Method and path | What it does |
|---|---|
| `GET /auth/csrf` | `{ "token" }` for the `X-CSRF-TOKEN` header. |
| `POST /auth/register` | Open sign-up. Body `{ "email", "password", "displayName"? }`. Creates a User account and signs in. `201` with `{ "user", "csrfToken" }`; `409` if the email is taken. |
| `POST /auth/login` | Body `{ "email", "password", "rememberMe"? }`. `200` with `{ "user", "csrfToken" }`; `401` wrong email or password; `403` account locked. |
| `POST /auth/logout` | Ends this session. |
| `POST /auth/logout-all` | Ends every session of this user, on all devices. |
| `POST /auth/forgot-password` | Body `{ "email" }`. Emails a reset link if the address has an account; `204` either way. `503` if email isn't set up. |
| `POST /auth/reset-password` | Body `{ "user", "token", "password" }`, from the emailed link (once, within 1 hour). Unlocks the account and ends every session. `204`; `400` for a weak password or a dead link. |
| `POST /auth/change-password` | Signed in. Body `{ "currentPassword", "newPassword" }`. Keeps this session and ends the others. `204`; `400` wrong or weak password; `403` after five wrong ones. |
| `GET /auth/me` | The signed-in user: `{ "id", "email", "displayName", "roles": ["User"] }`. |

Passwords: at least 8 characters with a lowercase letter and a digit. Five wrong passwords lock the account for 15 minutes.
The first admin is created at start-up from the `Admin:Email` and `Admin:Password` settings, with the Admin and User roles.

## Habits

| Method and path | What it does |
|---|---|
| `GET /habits` | Active habits in display order. Add `?includeArchived=true` to include deleted ones. |
| `POST /habits` | Create. Body: `{ "name", "emoji"?, "days"?, "id"?, "order"?, "reminderTime"? }`. `days` defaults to every day, `id` is generated if left out, `order` defaults to last. Returns `201` with the habit. |
| `PUT /habits/{id}` | Edit. Send only the fields to change: `{ "name"?, "emoji"?, "days"?, "order"?, "reminderTime"? }`; an empty `reminderTime` removes it. Returns the habit. |
| `PUT /habits/order` | Reorder. Body: `{ "ids": ["c", "a", "b"] }`; those habits get order 0, 1, 2 … |
| `DELETE /habits/{id}` | Archive. The habit is hidden and can't be edited or ticked, but its ticks are kept. |

A habit looks like:
`{ "id": "h1", "emoji": "water", "name": "Water Intake", "days": [1, 3, 5], "order": 0, "archivedAt": null, "reminderTime": "07:30" }`

Rules: `id` is 1–64 letters, digits, `-` or `_` (not `order`); `name` is required, at most 128 characters; `days` has at least one weekday; `reminderTime` is `HH:mm` in the user's time zone, or null. At most 500 habits per user, deleted ones included.

## Ticks

| Method and path | What it does |
|---|---|
| `GET /checks?month=2026-12` | Ticks in that month: `{ "month", "checks": [{ "habitId", "date" }] }`. Add `&includeArchived=true` for deleted habits' ticks. |
| `PUT /checks/{habitId}/{date}` | Body `{ "done": true }` ticks, `{ "done": false }` unticks. Both are safe to repeat. |

Rules:
- Any past date can be ticked. Days the habit isn't scheduled on can be ticked too.
- Future dates are rejected (`400`). "Future" is judged in the user's saved time zone; without one, dates up to today at UTC+14 are allowed.
- Deleted habits can't be ticked (`409`).

## Today

`GET /today` returns the user's today (in their time zone) and the habits scheduled for it:
`{ "date": "2026-12-22", "timeZone": "Asia/Kolkata", "habits": [{ "id", "emoji", "name", "done" }] }`.
`timeZone` is `null` until the app saves one; "today" is then the UTC date.

## Streaks and badges

`GET /progress` returns streaks and badges for the user's today (in their time zone):

```json
{
  "today": "2026-12-22",
  "totalTicks": 4,
  "perfectDays": 1,
  "perfectStreak": { "current": 1, "best": 1 },
  "habits": [{ "id": "read", "current": 3, "best": 3 }],
  "badges": [{ "id": "streak-read-3", "group": "read", "earned": true, "progress": 1 }]
}
```

- Streaks count consecutive ticked calendar days. The current streak counts back from today, or from yesterday if today isn't ticked yet.
- `habits` lists active habits only. `totalTicks` includes ticks of deleted (archived) habits.
- Badge ids: `first-check`, `checks-50`, `checks-100`, `checks-500`, `perfect-day`, `perfect-week`, `perfect-month` (group `global`), and `streak-{habitId}-{days}` for 3, 7, 14, 21, 30, 60 and 100 days (group = habit id). Names and icons live in the web app.
- `earned` means the rule is met now. The app keeps a badge shown as earned once it has been seen (`seenBadges` in settings).
- The rules match the web app's `stats.ts`; both are tested against `testdata/progress-cases.json`.

## Stats

`GET /stats?weeks=12&months=12` returns completion per habit and weekly/monthly trends for the user's today. `weeks` and `months` are optional (default 12, at most 52).

```json
{
  "today": "2026-12-22",
  "allTime": { "done": 20, "scheduled": 29, "completion": 0.69 },
  "habits": [{ "id": "read", "start": "2026-11-24", "allTime": { … }, "thisMonth": { … }, "currentStreak": 2, "bestStreak": 5 }],
  "weeks": [{ "period": "2026-12-21", "tally": { "done": 2, "scheduled": 2, "completion": 1 } }],
  "months": [{ "period": "2026-12", "tally": { … } }]
}
```

- **Completion** = ticks on scheduled days ÷ scheduled days. Ticks on unscheduled days don't count. `completion` is `null` when nothing was scheduled.
- Only days **up to today** count, so the current week or month isn't marked down for days still to come.
- A habit counts from its **start**: the day it was created (in the user's time zone), or its first tick if that is earlier.
- Weeks run **Monday to Sunday**; `period` is the Monday. Lists are oldest first and end with the current week or month.
- Deleted (archived) habits are left out.

## Settings

| Method and path | What it does |
|---|---|
| `PUT /settings` | Saves the app's settings object (theme, reminder time, seen badges …) as is. |
| `PUT /settings/time-zone` | Body `{ "timeZone": "Asia/Kolkata" }` (an IANA name). The app should send the browser's time zone after sign-in. |

Turning `notifyEnabled` on, or changing `reminderTime` (`"HH:mm"`), starts that day's reminder afresh: a time still to come is reminded today, one that has passed starts tomorrow.

## Reminders (push)

| Method and path | What it does |
|---|---|
| `GET /push/key` | `{ "publicKey" }`: the server's VAPID key, which the browser needs to subscribe. |
| `PUT /push/devices` | Body `{ "endpoint", "keys": { "p256dh", "auth" } }` (what `PushSubscription.toJSON()` gives). Adds this browser, or moves it to the current user. Only the browser makers' push services are accepted; at most 20 devices per user. |
| `DELETE /push/devices` | Body `{ "endpoint" }`. Stops reminders to that browser. |
| `POST /push/test` | Sends a sample reminder to all the user's devices: `{ "sent": 1 }`. |

Signing out everywhere, deactivating a user and resetting their password also remove their devices; each one adds itself again at the next sign-in there.

With reminders on (`notifyEnabled` in the settings), a habit with a `reminderTime` gets its own reminder then, on its days, if it isn't ticked.
Habits due at the same moment share one. The daily reminder (`reminderTime` in the settings) counts everything still open, except habits
whose own time is the same or later.

## Whole account (backup)

| Method and path | What it does |
|---|---|
| `GET /data` | Everything: `{ "habits", "checks": ["habitId\|yyyy-MM-dd"], "settings", "timeZone" }`. Includes deleted habits. |
| `PUT /data` | Restore a backup: replaces all habits, ticks and settings (the time zone is kept). Backups from the old app work: their monthly `goal` is ignored and habits become every-day habits. Future ticks are rejected. |

## Admin (Admin role only)

All routes are under `/api/admin`. Other users get `403`. Changes need the CSRF token like any other change.

| Method and path | What it does |
|---|---|
| `GET /admin/users` | Every user, newest first: `{ id, email, displayName, roles, createdAt, deactivated, lockedUntil, habits, ticks, lastTick, sessions }`. `habits` counts active habits; `sessions` counts signed-in sessions. |
| `GET /admin/users/{id}` | One user: `{ user, habits, progress, stats }`. `habits` includes deleted ones; `progress` and `stats` are what that user's `/progress` and `/stats` return. |
| `POST /admin/users` | Body `{ "email", "password", "displayName", "admin": false }`. Creates an account (User role, plus Admin if `admin` is true). `409` if the email is taken. |
| `PUT /admin/users/{id}` | Body `{ "email", "displayName" }`, both optional. Email is also the sign-in name. |
| `PUT /admin/users/{id}/role` | Body `{ "admin": true }` or `false`. Everyone keeps the User role. Ends the user's sessions so the change applies at once. |
| `POST /admin/users/{id}/deactivate` | Blocks sign-in (sign-in answers `403`, "deactivated") and ends all their sessions. Their data is kept. |
| `POST /admin/users/{id}/activate` | Undoes deactivation, and clears a temporary lockout after wrong passwords. |
| `POST /admin/users/{id}/reset-password` | Body `{ "password" }`. Sets a new password (same rules as sign-up) and ends their sessions. There is no email yet, so tell the user. |
| `DELETE /admin/users/{id}` | Deletes the account with all its habits, ticks, settings, sessions and push devices. Can't be undone. |
| `GET /admin/export` | Every account and all data, for the one-way sync to a local database: `{ version, exportedAt, users, roles, userRoles, userClaims, userLogins, userTokens, roleClaims, habits, checks, settings }`. Includes password hashes, so it is never cached and each call is logged. Sessions, cookie keys and push devices are not included. See `docs/deploy-azure.md`, step 7. |
| `GET /admin/dashboard` | `{ today, usage, users }`: usage across all users (users, admins, deactivated, new in 30 days, active in 7 days, habits, ticks, ticks per day for 30 days) and one row per user with completion (all time and this month), best current streak, perfect-day streak, badges earned, ticks in 30 days and last tick. |

- An admin can't deactivate, delete or remove the Admin role from **their own** account (`409`), so the app can't be left without an admin by accident.
- Deactivation uses Identity's lockout with no end date. A temporary lockout (5 wrong passwords, 15 minutes) shows as `lockedUntil`.
- Dashboard completion, streaks and badges use the same rules as each user's own Stats and Badges pages, for that user's today.
