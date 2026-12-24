import type { IconName } from './components/Icon.tsx';

export interface Habit {
  id: string;
  /** Icon name from components/Icon.tsx (older data may hold an emoji, which is still shown as text). */
  emoji: string;
  name: string;
  /** Weekdays the habit is scheduled on: 0 = Sunday … 6 = Saturday. Its monthly goal is all of them in that month. */
  days: number[];
  order: number;
  /** Set when the habit is deleted. Archived habits keep their history but are hidden everywhere. */
  archivedAt: string | null;
  /** "HH:mm": when to remind the user of this habit; null = only in the daily reminder. */
  reminderTime: string | null;
}

export type Theme = 'system' | 'light' | 'dark';

export interface Settings {
  seeded: boolean;
  theme: Theme;
  /** "HH:mm" */
  reminderTime: string;
  notifyEnabled: boolean;
  /** False or missing in accounts from before reminders were on by default (1.4.0). */
  notifyDefaulted: boolean;
  /** Date key of the last day a reminder notification was shown. */
  lastNotified: string | null;
  /** ISO timestamp of the last backup export. */
  lastBackup: string | null;
  /** Badge ids already celebrated; null until the first run has recorded them. */
  seenBadges: string[] | null;
  /** Desktop sidebar pinned collapsed (true) or expanded (false); null = decide by screen width. */
  sidebarCollapsed: boolean | null;
}

/** A check-in key: "<habitId>|<yyyy-mm-dd>". */
export type CheckKey = string;

/** habitId -> set of date keys on which it was done. */
export type ByHabit = Map<string, Set<string>>;

/** Month on screen; m is 0-based. */
export interface YearMonth {
  y: number;
  m: number;
}

export interface StoredData {
  habits: Habit[];
  checks: CheckKey[];
  settings: Settings | null;
  /** IANA time zone saved on the server, e.g. "Asia/Kolkata"; null until the app saves one. */
  timeZone: string | null;
}

export interface BackupData {
  habits: Habit[];
  checks: CheckKey[];
  settings: Partial<Settings>;
}

export interface Badge {
  id: string;
  icon: IconName;
  name: string;
  desc: string;
  /** 'global' for achievements, otherwise the habit id the streak badge belongs to. */
  group: string;
  earned: boolean;
  progress: number;
}

export interface WeekColor {
  strong: string;
  soft: string;
  head: string;
}

export type NotifState = NotificationPermission | 'unsupported';

/** The signed-in user, from GET /api/auth/me. */
export interface AuthUser {
  id: string;
  email: string;
  displayName: string | null;
  roles: string[];
}

/** The storage contract, implemented by the API client in storage/apiRepository.ts. */
export interface Repository {
  loadAll(): Promise<StoredData>;
  createHabit(habit: Habit): Promise<void>;
  updateHabit(habit: Habit): Promise<void>;
  reorderHabits(ids: string[]): Promise<void>;
  /** Deleting archives the habit: its history is kept. */
  archiveHabit(id: string): Promise<void>;
  setCheck(habitId: string, dateKey: string, done: boolean): Promise<void>;
  saveSettings(settings: Settings): Promise<void>;
  saveTimeZone(timeZone: string): Promise<void>;
  replaceAll(data: { habits: Habit[]; checks: CheckKey[]; settings: Settings }): Promise<void>;
}

/** Ticks on scheduled days out of scheduled days, up to today. completion is null when nothing was scheduled. */
export interface Tally {
  done: number;
  scheduled: number;
  completion: number | null;
}

/** GET /api/stats: rules in api/src/HabitTracker.Api/Domain/Stats.cs. */
export interface StatsReport {
  today: string;
  allTime: Tally;
  habits: { id: string; start: string; allTime: Tally; thisMonth: Tally; currentStreak: number; bestStreak: number }[];
  /** Monday-to-Sunday weeks (start date), oldest first. */
  weeks: { period: string; tally: Tally }[];
  /** Months as yyyy-MM, oldest first. */
  months: { period: string; tally: Tally }[];
}

// ---------- Admin (GET/POST /api/admin/...) ----------

export interface AdminUser {
  id: string;
  email: string;
  displayName: string | null;
  roles: string[];
  createdAt: string;
  deactivated: boolean;
  /** A temporary lockout after too many wrong passwords. */
  lockedUntil: string | null;
  habits: number;
  ticks: number;
  lastTick: string | null;
  sessions: number;
}

export interface AdminUserDetail {
  user: AdminUser;
  habits: Habit[];
  progress: {
    today: string;
    totalTicks: number;
    perfectDays: number;
    perfectStreak: { current: number; best: number };
    habits: { id: string; current: number; best: number }[];
    badges: { id: string; group: string; earned: boolean; progress: number }[];
  };
  stats: StatsReport;
}

export interface UserProgressRow {
  id: string;
  email: string;
  displayName: string | null;
  deactivated: boolean;
  habits: number;
  allTime: Tally;
  thisMonth: Tally;
  bestCurrentStreak: number;
  perfectDayStreak: number;
  badgesEarned: number;
  badgesTotal: number;
  ticksLast30Days: number;
  lastTick: string | null;
}

export interface AdminDashboard {
  today: string;
  usage: {
    users: number;
    admins: number;
    deactivated: number;
    newUsersLast30Days: number;
    activeUsersLast7Days: number;
    habits: number;
    ticks: number;
    last30Days: { date: string; ticks: number; users: number }[];
  };
  users: UserProgressRow[];
}
