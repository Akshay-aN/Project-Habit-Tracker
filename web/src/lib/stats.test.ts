// Pins down the existing streak and badge rules. The C# port in Phase 4 must match these.
import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { buildByHabit, computeBadges, monthStats, perfectDays, streakInfo } from './stats.ts';
import type { Habit } from '../types.ts';

const habit = (id: string, days: number[] = [0, 1, 2, 3, 4, 5, 6]): Habit => ({
  id,
  emoji: 'water',
  name: id,
  days,
  order: 0,
  archivedAt: null,
  reminderTime: null,
});
const days = (...keys: string[]) => new Set(keys);

describe('streakInfo', () => {
  it('is zero with no ticks', () => {
    expect(streakInfo(undefined, '2026-12-22')).toEqual({ current: 0, best: 0 });
    expect(streakInfo(new Set(), '2026-12-22')).toEqual({ current: 0, best: 0 });
  });

  it('counts back from today when today is ticked', () => {
    expect(streakInfo(days('2026-12-20', '2026-12-21', '2026-12-22'), '2026-12-22')).toEqual({ current: 3, best: 3 });
  });

  it('counts from yesterday when today is not ticked yet', () => {
    expect(streakInfo(days('2026-12-20', '2026-12-21'), '2026-12-22')).toEqual({ current: 2, best: 2 });
  });

  it('is broken by a missed day before yesterday', () => {
    expect(streakInfo(days('2026-12-19', '2026-12-20'), '2026-12-22').current).toBe(0);
  });

  it('keeps the longest run as best', () => {
    const s = days('2026-12-01', '2026-12-02', '2026-12-03', '2026-12-04', '2026-12-21', '2026-12-22');
    expect(streakInfo(s, '2026-12-22')).toEqual({ current: 2, best: 4 });
  });

  it('runs across month and year boundaries', () => {
    expect(streakInfo(days('2026-12-31', '2027-01-01'), '2027-01-01')).toEqual({ current: 2, best: 2 });
  });
});

describe('perfectDays', () => {
  it('returns days on which every habit was done', () => {
    const byHabit = buildByHabit(['a|2026-12-01', 'a|2026-12-02', 'b|2026-12-02']);
    expect([...perfectDays([habit('a'), habit('b')], byHabit)]).toEqual(['2026-12-02']);
  });

  it('is empty with no habits', () => {
    expect(perfectDays([], buildByHabit([])).size).toBe(0);
  });
});

describe('monthStats', () => {
  it('measures each habit against its scheduled days in the month', () => {
    // December 2026: Mondays are the 7th, 14th, 21st and 28th.
    const byHabit = buildByHabit(['mon|2026-12-07', 'mon|2026-12-14', 'daily|2026-12-01']);
    const s = monthStats([habit('mon', [1]), habit('daily')], byHabit, 2026, 11);
    expect(s.perHabit.map((h) => [h.done, h.goal])).toEqual([
      [2, 4],
      [1, 31],
    ]);
    expect(s.total).toBe(35);
    expect(s.done).toBe(3);
    expect(s.weeks).toHaveLength(5);
  });

  it('does not count ticks on unscheduled days toward the goal', () => {
    // 2026-12-08 is a Tuesday.
    const s = monthStats([habit('mon', [1])], buildByHabit(['mon|2026-12-08']), 2026, 11);
    expect(s.perHabit[0].done).toBe(0);
    expect(s.perDay[8]).toBe(0);
    expect(s.scheduledPerDay[8]).toBe(0);
    expect(s.scheduledPerDay[7]).toBe(1);
  });
});

describe('computeBadges', () => {
  const earned = (habits: Habit[], checks: string[], todayKey: string) => {
    const byHabit = buildByHabit(checks);
    return computeBadges(habits, byHabit, checks.length, perfectDays(habits, byHabit), todayKey)
      .filter((b) => b.earned)
      .map((b) => b.id);
  };

  it('awards First Step and the 3-day streak badge', () => {
    const ids = earned([habit('a')], ['a|2026-12-20', 'a|2026-12-21', 'a|2026-12-22'], '2026-12-22');
    expect(ids).toContain('first-check');
    expect(ids).toContain('streak-a-3');
    expect(ids).not.toContain('streak-a-7');
  });

  it('keys habit badges on best streak, so they stay earned after the streak breaks', () => {
    const ids = earned([habit('a')], ['a|2026-11-01', 'a|2026-11-02', 'a|2026-11-03'], '2026-12-22');
    expect(ids).toContain('streak-a-3');
  });

  it('awards Perfect Week for 7 perfect days in a row', () => {
    const checks = Array.from({ length: 7 }, (_, i) => `a|2026-12-0${i + 1}`);
    expect(earned([habit('a')], checks, '2026-12-22')).toContain('perfect-week');
  });

  it('awards Perfect Month when every habit is done on all its scheduled days', () => {
    // November 2026 Sundays: 1, 8, 15, 22, 29.
    const sundays = ['01', '08', '15', '22', '29'].map((d) => `sun|2026-11-${d}`);
    expect(earned([habit('sun', [0])], sundays, '2026-12-22')).toContain('perfect-month');
    expect(earned([habit('sun', [0])], sundays.slice(1), '2026-12-22')).not.toContain('perfect-month');
  });
});

// The same cases run in the API's ProgressTests, so the TypeScript and C# rules can't drift apart.
interface SharedCase {
  name: string;
  today: string;
  habits: { id: string; days: number[] }[];
  checks: string[];
  streaks: Record<string, [number, number]>;
  perfectStreak: [number, number];
  earned: string[];
  progress?: Record<string, number>;
}
const shared: { cases: SharedCase[] } = JSON.parse(readFileSync(new URL('../../../testdata/progress-cases.json', import.meta.url), 'utf8'));

describe('shared progress cases (testdata/progress-cases.json)', () => {
  it.each(shared.cases.map((c) => [c.name, c] as const))('%s', (_name, c) => {
    const habits = c.habits.map((h) => habit(h.id, h.days));
    const byHabit = buildByHabit(c.checks);
    for (const [id, [current, best]] of Object.entries(c.streaks)) {
      expect(streakInfo(byHabit.get(id), c.today)).toEqual({ current, best });
    }
    const perfect = perfectDays(habits, byHabit);
    const ps = streakInfo(perfect, c.today);
    expect([ps.current, ps.best]).toEqual(c.perfectStreak);

    const badges = computeBadges(habits, byHabit, c.checks.length, perfect, c.today);
    expect(
      badges
        .filter((b) => b.earned)
        .map((b) => b.id)
        .sort()
    ).toEqual([...c.earned].sort());
    for (const [id, value] of Object.entries(c.progress ?? {})) {
      expect(badges.find((b) => b.id === id)?.progress).toBeCloseTo(value, 9);
    }
  });
});
