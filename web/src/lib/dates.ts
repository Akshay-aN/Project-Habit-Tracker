import type { WeekColor } from '../types.ts';

export const pad = (n: number): string => String(n).padStart(2, '0');
export const MONTHS = [
  'January',
  'February',
  'March',
  'April',
  'May',
  'June',
  'July',
  'August',
  'September',
  'October',
  'November',
  'December',
];
export const DOW = ['S', 'M', 'T', 'W', 'T', 'F', 'S'];

// m is 0-based (0 = January). Keys are local dates, "yyyy-mm-dd".
export const dateKey = (y: number, m: number, d: number): string => `${y}-${pad(m + 1)}-${pad(d)}`;
export const toKey = (date: Date): string => dateKey(date.getFullYear(), date.getMonth(), date.getDate());
export const fromKey = (k: string): Date => {
  const [y, m, d] = k.split('-').map(Number);
  return new Date(y, m - 1, d);
};
export const daysInMonth = (y: number, m: number): number => new Date(y, m + 1, 0).getDate();

// Whole-day number, immune to daylight-saving shifts.
export const dayNum = (k: string): number => {
  const [y, m, d] = k.split('-').map(Number);
  return Math.round(Date.UTC(y, m - 1, d) / 864e5);
};
export const keyFromDayNum = (n: number): string => {
  const d = new Date(n * 864e5);
  return `${d.getUTCFullYear()}-${pad(d.getUTCMonth() + 1)}-${pad(d.getUTCDate())}`;
};
export const shiftKey = (k: string, days: number): string => keyFromDayNum(dayNum(k) + days);

// ---------- weekdays ----------
// Habits are scheduled on weekdays numbered like Date.getDay(): 0 = Sunday … 6 = Saturday.
export const EVERY_DAY: readonly number[] = [0, 1, 2, 3, 4, 5, 6];
export const WEEKDAY_SHORT = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];

/** Weekday of a date key. Day 0 (1970-01-01) was a Thursday. */
export const weekdayOf = (k: string): number => (((dayNum(k) + 4) % 7) + 7) % 7;

/** True when a habit with these weekdays is scheduled on the date. */
export const isScheduledOn = (days: readonly number[], k: string): boolean => days.includes(weekdayOf(k));

/** "Every day", "Weekdays", "Weekends" or e.g. "Mon, Wed, Fri". */
export function describeDays(days: readonly number[]): string {
  const set = new Set(days);
  if (set.size === 7) return 'Every day';
  if (set.size === 5 && ![0, 6].some((d) => set.has(d))) return 'Weekdays';
  if (set.size === 2 && set.has(0) && set.has(6)) return 'Weekends';
  // List Monday first, Sunday last.
  return [1, 2, 3, 4, 5, 6, 0]
    .filter((d) => set.has(d))
    .map((d) => WEEKDAY_SHORT[d])
    .join(', ');
}

// Weeks as in a printed tracker: 1–7, 8–14, 15–21, 22–28, 29–end.
export function monthWeeks(y: number, m: number): number[][] {
  const n = daysInMonth(y, m);
  const weeks: number[][] = [];
  for (let s = 1; s <= n; s += 7) {
    const days: number[] = [];
    for (let d = s; d <= Math.min(s + 6, n); d++) days.push(d);
    weeks.push(days);
  }
  return weeks;
}

export function friendlyDate(k: string, todayKey: string): string {
  if (k === todayKey) return 'Today';
  if (k === shiftKey(todayKey, -1)) return 'Yesterday';
  return fromKey(k).toLocaleDateString(undefined, { weekday: 'long', day: 'numeric', month: 'short' });
}

export const WEEK_COLORS: WeekColor[] = [
  { strong: '#a07d00', soft: 'rgba(240, 196, 64, .22)', head: '#111' },
  { strong: '#3b78d8', soft: 'rgba(80, 140, 230, .18)', head: '#3f3f3f' },
  { strong: '#c62828', soft: 'rgba(230, 90, 90, .18)', head: '#5f5f5f' },
  { strong: '#3d7a2a', soft: 'rgba(100, 170, 80, .20)', head: '#7f7f7f' },
  { strong: '#a64d79', soft: 'rgba(200, 110, 160, .20)', head: '#a3a3a3' },
];
