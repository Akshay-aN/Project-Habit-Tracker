// The single place the app talks to storage: the ASP.NET Core API (apiRepository.ts),
// plus the backup file format.
import { apiRepository } from './apiRepository.ts';
import { EVERY_DAY } from '../lib/dates.ts';
import type { BackupData, CheckKey, Habit, Repository, Settings } from '../types.ts';

export const repo: Repository = apiRepository;

export const BACKUP_APP_ID = 'habit-tracker';
const NOT_A_BACKUP = 'This file is not a Habit Tracker backup.';

export function buildBackup({ habits, checks, settings }: { habits: Habit[]; checks: Iterable<CheckKey>; settings: Settings }): string {
  return JSON.stringify(
    { app: BACKUP_APP_ID, version: 2, exportedAt: new Date().toISOString(), habits, checks: [...checks], settings },
    null,
    2
  );
}

const isValidTime = (t: unknown): t is string => typeof t === 'string' && /^([01]\d|2[0-3]):[0-5]\d$/.test(t);

const isValidDays = (d: unknown): d is number[] =>
  Array.isArray(d) && d.length > 0 && d.every((n) => Number.isInteger(n) && n >= 0 && n <= 6);

/**
 * Reads a backup file. Version 1 files (from the old app) have a monthly "goal" instead of weekdays:
 * those habits become every-day habits. Ticks of habits that aren't in the file are dropped, because the API
 * would refuse the whole file for one.
 */
export function parseBackup(text: string): BackupData {
  let data: unknown;
  try {
    data = JSON.parse(text);
  } catch {
    throw new Error(NOT_A_BACKUP);
  }
  const d = data as { app?: unknown; habits?: unknown; checks?: unknown; settings?: unknown } | null;
  if (d?.app !== BACKUP_APP_ID || !Array.isArray(d.habits) || !Array.isArray(d.checks)) {
    throw new Error(NOT_A_BACKUP);
  }
  const habits: Habit[] = d.habits
    .filter((h): h is Record<string, unknown> => !!h && typeof h.id === 'string' && typeof h.name === 'string')
    .map((h, i) => ({
      id: h.id as string,
      name: h.name as string,
      emoji: typeof h.emoji === 'string' ? h.emoji : 'check',
      days: isValidDays(h.days) ? h.days : [...EVERY_DAY],
      order: typeof h.order === 'number' ? h.order : i,
      archivedAt: typeof h.archivedAt === 'string' ? h.archivedAt : null,
      reminderTime: isValidTime(h.reminderTime) ? h.reminderTime : null,
    }));
  const ids = new Set(habits.map((h) => h.id));
  const checks = d.checks.filter(
    (k): k is string => typeof k === 'string' && /^[^|]+\|\d{4}-\d{2}-\d{2}$/.test(k) && ids.has(k.split('|')[0])
  );
  const settings = d.settings && typeof d.settings === 'object' ? (d.settings as Partial<Settings>) : {};
  return { habits, checks, settings };
}
