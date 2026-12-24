import { describe, expect, it } from 'vitest';
import { dailyLeft, dueHabits, onByDefault } from './reminders.ts';
import type { Habit, Settings } from '../types.ts';

const TODAY = '2026-12-22'; // a Tuesday
const habit = (id: string, reminderTime: string | null, days = [0, 1, 2, 3, 4, 5, 6]): Habit => ({
  id,
  emoji: 'water',
  name: id,
  days,
  order: 0,
  archivedAt: null,
  reminderTime,
});
const due = (h: Habit, minutes: number, done: string[] = [], handled: string[] = []) =>
  dueHabits([h], new Map([[h.id, new Set(done)]]), TODAY, minutes, new Set(handled)).length === 1;

describe('reminders of single habits', () => {
  it('come at their own time, up to 3 hours late', () => {
    const h = habit('water', '08:00');
    expect([479, 480, 660, 661].map((m) => due(h, m))).toEqual([false, true, true, false]);
  });

  it('skip habits that are ticked, already reminded, not for today or without a time', () => {
    expect(due(habit('water', '08:00'), 480, [TODAY])).toBe(false);
    expect(due(habit('water', '08:00'), 480, [], ['water'])).toBe(false);
    expect(due(habit('water', '08:00', [0]), 480)).toBe(false);
    expect(due(habit('water', null), 480)).toBe(false);
  });
});

it('reminders are turned on once, unless the user had turned them off', () => {
  const on = (notifyEnabled: boolean, notifyDefaulted: boolean, permission: 'default' | 'granted') =>
    onByDefault({ notifyEnabled, notifyDefaulted } as Settings, permission).notifyEnabled;
  expect(on(false, false, 'default')).toBe(true);
  expect(on(false, false, 'granted')).toBe(false);
  expect(on(false, true, 'default')).toBe(false);
  expect(on(true, false, 'granted')).toBe(true);
});

it('the daily reminder leaves out habits whose own time is not over', () => {
  const habits = [habit('none', null), habit('missed', '19:59'), habit('same', '20:00'), habit('later', '22:00')];
  expect(dailyLeft(habits, new Map(), TODAY, '20:00')).toBe(2);
});
