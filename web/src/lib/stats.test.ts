// Pins down the existing streak and badge rules. The C# port in Phase 4 must match these.
import { describe, expect, it } from 'vitest';
import { buildByHabit, computeBadges, monthStats, perfectDays, streakInfo } from './stats.ts';
import type { Habit } from '../types.ts';

const habit = (id: string, goal = 31): Habit => ({ id, emoji: 'water', name: id, goal, order: 0 });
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
  it('measures each habit against its goal, capped at 100%', () => {
    const byHabit = buildByHabit(['a|2026-12-01', 'a|2026-12-02']);
    const s = monthStats([habit('a', 2), habit('b', 4)], byHabit, 2026, 11);
    expect(s.perHabit.map((h) => h.pct)).toEqual([1, 0]);
    expect(s.perDay[1]).toBe(1);
    expect(s.weeks).toHaveLength(5);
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

  it('awards Perfect Month when every habit reaches its goal in a month', () => {
    const ids = earned([habit('a', 2)], ['a|2026-12-01', 'a|2026-12-15'], '2026-12-22');
    expect(ids).toContain('perfect-month');
  });
});
