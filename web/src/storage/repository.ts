// The single place the app talks to storage: the ASP.NET Core API (apiRepository.ts),
// plus the backup file format.
import { apiRepository } from './apiRepository.ts';
import { EVERY_DAY } from '../lib/dates.ts';
import type { BackupData, CheckKey, Habit, Repository, Settings } from '../types.ts';

export const repo: Repository = apiRepository;

export const BACKUP_APP_ID = 'habit-tracker';

export function buildBackup({ habits, checks, settings }: { habits: Habit[]; checks: Iterable<CheckKey>; settings: Settings }): string {
  return JSON.stringify(
    { app: BACKUP_APP_ID, version: 2, exportedAt: new Date().toISOString(), habits, checks: [...checks], settings },
    null,
    2
  );
}

const isValidDays = (d: unknown): d is number[] =>
  Array.isArray(d) && d.length > 0 && d.every((n) => Number.isInteger(n) && n >= 0 && n <= 6);

/**
 * Reads a backup file. Version 1 files (from the old app) have a monthly "goal" instead of weekdays:
 * those habits become every-day habits.
 */
export function parseBackup(text: string): BackupData {
  const data: unknown = JSON.parse(text);
  const d = data as { app?: unknown; habits?: unknown; checks?: unknown; settings?: unknown } | null;
  if (d?.app !== BACKUP_APP_ID || !Array.isArray(d.habits) || !Array.isArray(d.checks)) {
    throw new Error('This file is not a Habit Tracker backup.');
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
    }));
  const checks = d.checks.filter((k): k is string => typeof k === 'string' && /\|\d{4}-\d{2}-\d{2}$/.test(k));
  const settings = d.settings && typeof d.settings === 'object' ? (d.settings as Partial<Settings>) : {};
  return { habits, checks, settings };
}
