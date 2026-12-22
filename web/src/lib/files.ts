import { goalFor } from './stats.ts';
import type { ByHabit, Habit } from '../types.ts';

export function downloadFile(filename: string, content: string | Blob, type: string): void {
  const blob = content instanceof Blob ? content : new Blob([content], { type });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 2000);
}

const p = (n: number): string => String(n).padStart(2, '0');

// A daily repeating calendar event with an alarm: works on iPhone, Android and desktop
// calendars, and alerts even when the app is closed.
export function buildReminderIcs(time: string): string {
  const [h, m] = time.split(':').map(Number);
  const now = new Date();
  const day = `${now.getFullYear()}${p(now.getMonth() + 1)}${p(now.getDate())}`;
  const endMin = h * 60 + m + 10;
  const end = `${p(Math.floor(endMin / 60) % 24)}${p(endMin % 60)}00`;
  const stamp = now
    .toISOString()
    .replace(/[-:]/g, '')
    .replace(/\.\d{3}/, '');
  return [
    'BEGIN:VCALENDAR',
    'VERSION:2.0',
    'PRODID:-//Habit Tracker//EN',
    'CALSCALE:GREGORIAN',
    'METHOD:PUBLISH',
    'BEGIN:VEVENT',
    `UID:habit-reminder-${now.getTime()}@habit-tracker`,
    `DTSTAMP:${stamp}`,
    `DTSTART:${day}T${p(h)}${p(m)}00`,
    `DTEND:${day}T${endMin >= 1440 ? '235900' : end}`,
    'RRULE:FREQ=DAILY',
    'SUMMARY:✅ Track your habits',
    "DESCRIPTION:Open Habit Tracker and tick off today's habits. Keep your streak alive! 🔥",
    'BEGIN:VALARM',
    'ACTION:DISPLAY',
    'DESCRIPTION:Track your habits',
    'TRIGGER:PT0M',
    'END:VALARM',
    'END:VEVENT',
    'END:VCALENDAR',
    '',
  ].join('\r\n');
}

export function buildMonthCsv(habits: Habit[], byHabit: ByHabit, y: number, m: number, dim: number): string {
  const esc = (s: string) => `"${s.replace(/"/g, '""')}"`;
  const head: (string | number)[] = ['Habit', ...Array.from({ length: dim }, (_, i) => i + 1), 'Done', 'Goal'];
  const rows = habits.map((h) => {
    const set = byHabit.get(h.id) ?? new Set<string>();
    const cells = Array.from({ length: dim }, (_, i) => (set.has(`${y}-${p(m + 1)}-${p(i + 1)}`) ? 1 : 0));
    return [esc(h.name), ...cells, cells.reduce<number>((a, b) => a + b, 0), goalFor(h, y, m)];
  });
  return '\uFEFF' + [head, ...rows].map((r) => r.join(',')).join('\r\n');
}
