import type { IconName } from './components/Icon.tsx';

export interface Habit {
  id: string;
  /** Icon name from components/Icon.tsx (older data may hold an emoji, which is still shown as text). */
  emoji: string;
  name: string;
  /** Days per month the user aims for (1–31, capped to the month's length). */
  goal: number;
  order: number;
}

export type Theme = 'system' | 'light' | 'dark';

export interface Settings {
  seeded: boolean;
  theme: Theme;
  /** "HH:mm" */
  reminderTime: string;
  notifyEnabled: boolean;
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

/** The storage contract. Swap the implementation (e.g. a .NET Web API client) in storage/repository.ts. */
export interface Repository {
  loadAll(): Promise<StoredData>;
  saveHabits(habits: Habit[]): Promise<void>;
  deleteHabit(id: string): Promise<void>;
  setCheck(habitId: string, dateKey: string, done: boolean): Promise<void>;
  saveSettings(settings: Settings): Promise<void>;
  replaceAll(data: { habits: Habit[]; checks: CheckKey[]; settings: Settings }): Promise<void>;
}
