// The single place the app talks to storage.
//
// Default: offline-first IndexedDB. To switch to the ASP.NET Core backend
// (HabitTracker.Api), uncomment the apiRepository import and flip the export.
// Both implement the `Repository` interface in src/types.ts — nothing else changes.
import { indexedDbRepository } from './indexedDb.ts';
import { apiRepository } from './apiRepository.ts';
import { authEnabled } from '../authConfig.ts';
import type { BackupData, CheckKey, Habit, Repository, Settings } from '../types.ts';

// Without Auth0 configured the API would reject every call, so fall back to local storage.
export const repo: Repository = authEnabled ? apiRepository : indexedDbRepository;
export { requestPersistentStorage } from './indexedDb.ts';

export const BACKUP_APP_ID = 'habit-tracker';

export function buildBackup({ habits, checks, settings }: { habits: Habit[]; checks: Iterable<CheckKey>; settings: Settings }): string {
  return JSON.stringify(
    { app: BACKUP_APP_ID, version: 1, exportedAt: new Date().toISOString(), habits, checks: [...checks], settings },
    null,
    2
  );
}

const isHabit = (h: unknown): h is Habit => !!h && typeof (h as Habit).id === 'string' && typeof (h as Habit).name === 'string';

export function parseBackup(text: string): BackupData {
  const data: unknown = JSON.parse(text);
  const d = data as { app?: unknown; habits?: unknown; checks?: unknown; settings?: unknown } | null;
  if (d?.app !== BACKUP_APP_ID || !Array.isArray(d.habits) || !Array.isArray(d.checks)) {
    throw new Error('This file is not a Habit Tracker backup.');
  }
  const habits = d.habits.filter(isHabit);
  const checks = d.checks.filter((k): k is string => typeof k === 'string' && /\|\d{4}-\d{2}-\d{2}$/.test(k));
  const settings = d.settings && typeof d.settings === 'object' ? (d.settings as Partial<Settings>) : {};
  return { habits, checks, settings };
}
