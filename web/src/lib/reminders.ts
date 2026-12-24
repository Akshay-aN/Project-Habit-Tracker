// Which reminders are due, for browsers without push: only while the app is open. The server follows the
// same rules for everyone else (Push/ReminderService.cs).
import { isScheduledOn } from './dates.ts';
import type { ByHabit, Habit, NotifState, Settings } from '../types.ts';

/**
 * Reminders are on by default. Turns them on once in accounts from before that, except where this browser
 * already has permission: there, "off" was most likely the user's own choice.
 */
export const onByDefault = (s: Settings, permission: NotifState): Settings =>
  s.notifyDefaulted ? s : { ...s, notifyDefaulted: true, notifyEnabled: s.notifyEnabled || permission !== 'granted' };

/** A reminder this late is no longer useful. Same as ReminderPlan.LatestDelay. */
const LATEST_DELAY = 180;

export const minutesOf = (time: string): number => {
  const [h, m] = time.split(':').map(Number);
  return h * 60 + m;
};

const openToday = (habits: Habit[], byHabit: ByHabit, today: string): Habit[] =>
  habits.filter((h) => isScheduledOn(h.days, today) && !byHabit.get(h.id)?.has(today));

/** Unticked habits whose own time has come. `minutes` is the time of day now; `handled` holds the ids already dealt with today. */
export function dueHabits(habits: Habit[], byHabit: ByHabit, today: string, minutes: number, handled: ReadonlySet<string>): Habit[] {
  return openToday(habits, byHabit, today).filter((h) => {
    if (!h.reminderTime || handled.has(h.id)) return false;
    const late = minutes - minutesOf(h.reminderTime);
    return late >= 0 && late <= LATEST_DELAY;
  });
}

/** How many habits the daily reminder mentions: not those whose own reminder comes at the same time or later. */
export const dailyLeft = (habits: Habit[], byHabit: ByHabit, today: string, dailyTime: string): number =>
  openToday(habits, byHabit, today).filter((h) => !h.reminderTime || h.reminderTime < dailyTime).length;

// The habits already dealt with today, kept in this browser.
const KEY = 'habit-reminders-shown';

export function handledToday(today: string): Set<string> {
  try {
    const saved = JSON.parse(localStorage.getItem(KEY) ?? 'null') as { day: string; ids: string[] } | null;
    return new Set(saved?.day === today ? saved.ids : []);
  } catch {
    return new Set();
  }
}

/** Marks habits as dealt with today, or (with `handled` false) as still to be reminded. */
export function markHandled(today: string, ids: string[], handled = true): void {
  const all = handledToday(today);
  for (const id of ids) {
    if (handled) all.add(id);
    else all.delete(id);
  }
  localStorage.setItem(KEY, JSON.stringify({ day: today, ids: [...all] }));
}
