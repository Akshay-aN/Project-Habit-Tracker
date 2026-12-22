import { daysInMonth, monthWeeks, dateKey, dayNum, keyFromDayNum, isScheduledOn } from './dates.ts';
import type { Badge, ByHabit, CheckKey, Habit } from '../types.ts';
import type { IconName } from '../components/Icon.tsx';

export interface HabitMonth {
  habit: Habit;
  /** Ticks on the habit's scheduled days. */
  done: number;
  /** The habit's scheduled days in the month. */
  goal: number;
  pct: number;
}
export interface WeekStats {
  days: number[];
  done: number;
  total: number;
  pct: number;
}
export interface MonthStats {
  dim: number;
  weeks: number[][];
  /** 1-based: perDay[d] = habits scheduled on day d that were done */
  perDay: number[];
  /** 1-based: scheduledPerDay[d] = habits scheduled on day d */
  scheduledPerDay: number[];
  perHabit: HabitMonth[];
  perWeek: WeekStats[];
  /** Scheduled habit-days done, out of total scheduled habit-days. */
  done: number;
  total: number;
  pct: number;
}
export interface Streak {
  current: number;
  best: number;
}

// checks (Set of "id|date") -> Map(habitId -> Set(date))
export function buildByHabit(checks: Iterable<CheckKey>): ByHabit {
  const map: ByHabit = new Map();
  for (const k of checks) {
    const i = k.lastIndexOf('|');
    const id = k.slice(0, i);
    let set = map.get(id);
    if (!set) map.set(id, (set = new Set()));
    set.add(k.slice(i + 1));
  }
  return map;
}

/** A habit's monthly goal: its scheduled days in that month (m is 0-based). */
export function goalFor(habit: Habit, y: number, m: number): number {
  let n = 0;
  for (let d = 1; d <= daysInMonth(y, m); d++) if (isScheduledOn(habit.days, dateKey(y, m, d))) n++;
  return n;
}

/** Ticks on the habit's scheduled days in a month. Ticks on other days don't count toward the goal. */
function scheduledDone(habit: Habit, dates: Set<string> | undefined, y: number, m: number): number {
  let n = 0;
  for (let d = 1; d <= daysInMonth(y, m); d++) {
    const k = dateKey(y, m, d);
    if (dates?.has(k) && isScheduledOn(habit.days, k)) n++;
  }
  return n;
}

// Streaks count calendar days (agreed in project-scope.md), whatever the habit's schedule.
// current = run ending today (or yesterday, so an unticked "today" doesn't break it yet)
export function streakInfo(dates: Set<string> | undefined, todayKey: string): Streak {
  if (!dates || !dates.size) return { current: 0, best: 0 };
  const nums = [...dates].map(dayNum).sort((a, b) => a - b);
  let best = 1;
  let run = 1;
  for (let i = 1; i < nums.length; i++) {
    run = nums[i] === nums[i - 1] + 1 ? run + 1 : nums[i] === nums[i - 1] ? run : 1;
    if (run > best) best = run;
  }
  let n = dates.has(todayKey) ? dayNum(todayKey) : dayNum(todayKey) - 1;
  let current = 0;
  while (dates.has(keyFromDayNum(n))) {
    current++;
    n--;
  }
  return { current, best };
}

// Days on which every habit was done (calendar days, like streaks).
export function perfectDays(habits: Habit[], byHabit: ByHabit): Set<string> {
  if (!habits.length) return new Set();
  const sets = habits.map((h) => byHabit.get(h.id) ?? new Set<string>()).sort((a, b) => a.size - b.size);
  return new Set([...sets[0]].filter((d) => sets.every((s) => s.has(d))));
}

export function monthStats(habits: Habit[], byHabit: ByHabit, y: number, m: number): MonthStats {
  const dim = daysInMonth(y, m);
  const weeks = monthWeeks(y, m);
  const perDay: number[] = Array(dim + 1).fill(0);
  const scheduledPerDay: number[] = Array(dim + 1).fill(0);
  const perHabit = habits.map((h): HabitMonth => {
    const set = byHabit.get(h.id);
    let done = 0;
    let goal = 0;
    for (let d = 1; d <= dim; d++) {
      const k = dateKey(y, m, d);
      if (!isScheduledOn(h.days, k)) continue;
      goal++;
      scheduledPerDay[d]++;
      if (set?.has(k)) {
        done++;
        perDay[d]++;
      }
    }
    return { habit: h, done, goal, pct: goal ? Math.min(done / goal, 1) : 0 };
  });
  const perWeek = weeks.map((days): WeekStats => {
    const done = days.reduce((s, d) => s + perDay[d], 0);
    const total = days.reduce((s, d) => s + scheduledPerDay[d], 0);
    return { days, done, total, pct: total ? done / total : 0 };
  });
  const done = perDay.reduce((a, b) => a + b, 0);
  const total = scheduledPerDay.reduce((a, b) => a + b, 0);
  return { dim, weeks, perDay, scheduledPerDay, perHabit, perWeek, done, total, pct: total ? done / total : 0 };
}

// ---------- Badges ----------
export const STREAK_MILESTONES = [
  { days: 3, icon: 'seedling', name: 'Getting Started' },
  { days: 7, icon: 'fire', name: 'One Week' },
  { days: 14, icon: 'bolt', name: 'Two Weeks' },
  { days: 21, icon: 'muscle', name: 'Habit Formed' },
  { days: 30, icon: 'medal', name: 'One Month' },
  { days: 60, icon: 'rocket', name: 'Unstoppable' },
  { days: 100, icon: 'crown', name: 'Legend' },
] as const;

export function computeBadges(habits: Habit[], byHabit: ByHabit, checksCount: number, perfect: Set<string>, todayKey: string): Badge[] {
  const perfectStreak = streakInfo(perfect, todayKey);

  // Perfect Month: in some month, every habit was done on all of its scheduled days.
  const months = new Set([...perfect].map((k) => k.slice(0, 7)));
  for (const set of byHabit.values()) for (const k of set) months.add(k.slice(0, 7));
  let perfectMonth = false;
  if (habits.length) {
    for (const ym of months) {
      const [y, mm] = ym.split('-').map(Number);
      const ok = habits.every((h) => scheduledDone(h, byHabit.get(h.id), y, mm - 1) >= goalFor(h, y, mm - 1));
      if (ok) {
        perfectMonth = true;
        break;
      }
    }
  }

  const g = (id: string, icon: IconName, name: string, desc: string, value: number, target: number): Badge => ({
    id,
    icon,
    name,
    desc,
    group: 'global',
    earned: value >= target,
    progress: Math.min(value / target, 1),
  });
  const list: Badge[] = [
    g('first-check', 'footprints', 'First Step', 'Tick your first habit', checksCount, 1),
    g('checks-50', 'target', 'Half Century', '50 habits completed', checksCount, 50),
    g('checks-100', 'hundred', 'Century', '100 habits completed', checksCount, 100),
    g('checks-500', 'trophy', 'Champion', '500 habits completed', checksCount, 500),
    g('perfect-day', 'star', 'Perfect Day', 'Complete every habit in one day', perfect.size, 1),
    g('perfect-week', 'stars', 'Perfect Week', '7 perfect days in a row', perfectStreak.best, 7),
    {
      id: 'perfect-month',
      icon: 'crown',
      name: 'Perfect Month',
      desc: 'Do every habit on all its scheduled days in a month',
      group: 'global',
      earned: perfectMonth,
      progress: perfectMonth ? 1 : 0,
    },
  ];

  for (const h of habits) {
    const { best } = streakInfo(byHabit.get(h.id), todayKey);
    for (const ms of STREAK_MILESTONES) {
      list.push({
        id: `streak-${h.id}-${ms.days}`,
        icon: ms.icon,
        name: `${ms.days}-day streak`,
        desc: `${h.name}: ${ms.name}`,
        group: h.id,
        earned: best >= ms.days,
        progress: Math.min(best / ms.days, 1),
      });
    }
  }
  return list;
}
