# Habit Tracker (React + TypeScript PWA)

Monthly habit grid, Today checklist, stats dashboard, streaks and badges, reminders.
Works offline and installs to your phone's home screen.

## Run on this computer

```
npm install
npm run dev
```

Open the `Local` URL it prints.

## Try it on your phone (same Wi-Fi)

`npm run dev` also prints a `Network` URL (e.g. `http://192.168.1.20:5173`). Open it on your phone.
Over plain `http` the app works, but **Install to Home Screen and notifications need HTTPS**, so for daily use, deploy it (next section).

## Put it online (free, HTTPS) for daily phone use

```
npm run build
```

This creates a `dist` folder. Host that folder on any static host, for example:

- **Netlify Drop**: go to app.netlify.com/drop and drag the `dist` folder in.
- **GitHub Pages**, **Vercel**, **Cloudflare Pages**, or IIS: any static hosting works (the build uses relative paths).

Then open the URL on your phone:

- **iPhone (Safari)**: Share → Add to Home Screen
- **Android (Chrome)**: menu ⋮ → Install app / Add to Home screen

## Where the data lives

- Everything is stored **on the device** in the browser's IndexedDB. No server, no login.
- Each device/browser has its own data. Use **Settings → Back up (JSON)** and **Restore** to move it.
- Clearing the browser's site data deletes it, so back up regularly (the app reminds you weekly).

## Reminders

- **Calendar reminder** (Settings → Add to calendar): downloads a daily repeating `.ics` event with an alert. Most reliable: fires even when the app is closed.
- **App notifications**: fire at your reminder time while the app is open or in the background. A closed web app can't be woken without a push server (that's what a future backend would add).

## Project layout

```
src/
  types.ts               shared types (Habit, Settings, Badge, Repository…)
  storage/indexedDb.ts   on-device database
  storage/repository.ts  the only storage entry point (swap here for a backend)
  lib/stats.ts           month stats, streaks, badges
  lib/dates.ts           date helpers, week colours
  lib/files.ts           backup, CSV and calendar (.ics) files
  components/*.tsx       Today, Month, Stats, Badges, Settings screens
  sw.ts                  service worker (offline), built to dist/sw.js
public/                  manifest, icons
scripts/make-icons.ts    regenerates the PNG icons (npm run icons)
```

## Scripts

```
npm run dev        start the dev server
npm run typecheck  TypeScript check (app + service worker)
npm run build      type-check, then build to dist/
npm run preview    serve the built dist/ folder
```

## Adding a .NET Core + MySQL backend later

Create an `apiRepository` that implements the `Repository` interface in `src/types.ts`
(`loadAll`, `saveHabits`, `deleteHabit`, `setCheck`, `saveSettings`, `replaceAll`) by calling your
Web API with `fetch`, and export it from `src/storage/repository.ts`. Suggested tables:
`Habits(Id, UserId, Name, Emoji, Goal, SortOrder)`, `Checks(HabitId, Date)`, `Settings(UserId, Json)`.
The backend would also enable cross-device sync and real push reminders (Web Push).
