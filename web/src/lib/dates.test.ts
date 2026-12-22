import { describe, expect, it } from 'vitest';
import { describeDays, isScheduledOn, weekdayOf } from './dates.ts';

describe('weekdays', () => {
  it('works out the weekday of a date key', () => {
    expect(weekdayOf('2026-12-20')).toBe(0); // Sunday
    expect(weekdayOf('2026-12-22')).toBe(2); // Tuesday
    expect(weekdayOf('1969-12-31')).toBe(3); // Wednesday, before day 0
  });

  it('checks whether a habit is scheduled on a date', () => {
    expect(isScheduledOn([1, 3, 5], '2026-12-21')).toBe(true); // Monday
    expect(isScheduledOn([1, 3, 5], '2026-12-22')).toBe(false); // Tuesday
  });

  it('describes schedules in words', () => {
    expect(describeDays([0, 1, 2, 3, 4, 5, 6])).toBe('Every day');
    expect(describeDays([1, 2, 3, 4, 5])).toBe('Weekdays');
    expect(describeDays([6, 0])).toBe('Weekends');
    expect(describeDays([5, 1, 3])).toBe('Mon, Wed, Fri');
    expect(describeDays([0, 2])).toBe('Tue, Sun');
  });
});
