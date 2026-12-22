# API Reference

All endpoints are under `/api` and need a signed-in user. Errors use RFC 7807 problem details:
`{ "status": 400, "title": "...", "error": "...", "errors": { "field": ["..."] } }`.

Dates are `yyyy-MM-dd`. Weekdays are numbers: `0` = Sunday … `6` = Saturday (same as JavaScript's `Date.getDay()`).

## Habits

| Method and path | What it does |
|---|---|
| `GET /habits` | Active habits in display order. Add `?includeArchived=true` to include deleted ones. |
| `POST /habits` | Create. Body: `{ "name", "emoji"?, "days"?, "id"?, "order"? }`. `days` defaults to every day, `id` is generated if left out, `order` defaults to last. Returns `201` with the habit. |
| `PUT /habits/{id}` | Edit. Send only the fields to change: `{ "name"?, "emoji"?, "days"?, "order"? }`. Returns the habit. |
| `PUT /habits/order` | Reorder. Body: `{ "ids": ["c", "a", "b"] }`; those habits get order 0, 1, 2 … |
| `DELETE /habits/{id}` | Archive. The habit is hidden and can't be edited or ticked, but its ticks are kept. |

A habit looks like:
`{ "id": "h1", "emoji": "water", "name": "Water Intake", "days": [1, 3, 5], "order": 0, "archivedAt": null }`

Rules: `id` is 1–64 letters, digits, `-` or `_` (not `order`); `name` is required, at most 128 characters; `days` has at least one weekday. At most 500 habits per user, deleted ones included.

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

## Settings

| Method and path | What it does |
|---|---|
| `PUT /settings` | Saves the app's settings object (theme, reminder time, seen badges …) as is. |
| `PUT /settings/time-zone` | Body `{ "timeZone": "Asia/Kolkata" }` (an IANA name). The app should send the browser's time zone after sign-in. |

## Whole account (backup)

| Method and path | What it does |
|---|---|
| `GET /data` | Everything: `{ "habits", "checks": ["habitId\|yyyy-MM-dd"], "settings", "timeZone" }`. Includes deleted habits. |
| `PUT /data` | Restore a backup: replaces all habits, ticks and settings (the time zone is kept). Backups from the old app work: their monthly `goal` is ignored and habits become every-day habits. Future ticks are rejected. |
