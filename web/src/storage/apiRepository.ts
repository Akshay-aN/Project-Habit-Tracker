// Habit data stored by the ASP.NET Core API (see docs/api.md). Implements the Repository interface.
import { request, send } from '../lib/api.ts';
import type { CheckKey, Habit, Repository, Settings, StoredData } from '../types.ts';

interface ApiHabit {
  id: string;
  emoji: string;
  name: string;
  days: number[];
  order: number;
  archivedAt: string | null;
  reminderTime?: string | null;
}

const fromApi = (h: ApiHabit): Habit => ({ ...h, archivedAt: h.archivedAt ?? null, reminderTime: h.reminderTime ?? null });
// An empty reminderTime removes it; null would leave it as it is.
const toApi = (h: Habit) => ({ id: h.id, emoji: h.emoji, name: h.name, days: h.days, order: h.order, reminderTime: h.reminderTime ?? '' });
const path = (id: string) => `/habits/${encodeURIComponent(id)}`;

export const apiRepository: Repository = {
  async loadAll(): Promise<StoredData> {
    const data = await request<{ habits: ApiHabit[]; checks: CheckKey[]; settings: Settings | null; timeZone: string | null }>('/data');
    return { habits: data.habits.map(fromApi), checks: data.checks, settings: data.settings, timeZone: data.timeZone };
  },

  createHabit: (habit) => send('POST', '/habits', toApi(habit)),

  updateHabit: (habit) => {
    const { emoji, name, days, order, reminderTime } = toApi(habit);
    return send('PUT', path(habit.id), { emoji, name, days, order, reminderTime });
  },

  reorderHabits: (ids) => send('PUT', '/habits/order', { ids }),

  archiveHabit: (id) => send('DELETE', path(id)),

  setCheck: (habitId, dateKey, done) => send('PUT', `/checks/${encodeURIComponent(habitId)}/${encodeURIComponent(dateKey)}`, { done }),

  saveSettings: (settings) => send('PUT', '/settings', settings),

  saveTimeZone: (timeZone) => send('PUT', '/settings/time-zone', { timeZone }),

  replaceAll: ({ habits, checks, settings }) =>
    send('PUT', '/data', { habits: habits.map((h) => ({ ...toApi(h), archivedAt: h.archivedAt })), checks, settings }),
};
