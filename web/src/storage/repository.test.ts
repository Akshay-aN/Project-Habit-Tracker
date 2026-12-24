import { describe, expect, it } from 'vitest';
import { buildBackup, parseBackup } from './repository.ts';
import type { Settings } from '../types.ts';

describe('backups', () => {
  it('reads a backup from the old app, turning monthly goals into every-day habits', () => {
    const old = JSON.stringify({
      app: 'habit-tracker',
      version: 1,
      habits: [{ id: 'h1', emoji: 'water', name: 'Water', goal: 20, order: 3 }],
      checks: ['h1|2026-12-01', 'not a check', 'deleted|2026-12-01'],
      settings: { theme: 'dark' },
    });
    const data = parseBackup(old);
    expect(data.habits).toEqual([
      { id: 'h1', emoji: 'water', name: 'Water', days: [0, 1, 2, 3, 4, 5, 6], order: 3, archivedAt: null, reminderTime: null },
    ]);
    expect(data.checks).toEqual(['h1|2026-12-01']);
    expect(data.settings).toEqual({ theme: 'dark' });
  });

  it('round-trips weekdays, archived habits and reminder times', () => {
    const habits = [
      { id: 'gym', emoji: 'workout', name: 'Gym', days: [1, 3], order: 0, archivedAt: '2026-12-01T00:00:00Z', reminderTime: '07:30' },
    ];
    const text = buildBackup({ habits, checks: ['gym|2026-11-30'], settings: { theme: 'light' } as Settings });
    expect(parseBackup(text).habits).toEqual(habits);
  });

  it('rejects files that are not backups', () => {
    expect(() => parseBackup('holiday photos')).toThrow('not a Habit Tracker backup');
    expect(() => parseBackup('{"app":"something-else","habits":[],"checks":[]}')).toThrow('not a Habit Tracker backup');
  });
});
