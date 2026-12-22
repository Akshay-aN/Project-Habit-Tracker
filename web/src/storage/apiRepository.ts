// Cloud-backed storage talking to the ASP.NET Core API (HabitTracker.Api).
// Implements the same `Repository` interface as indexedDbRepository, so the UI
// is agnostic to which one is active — swap the export in repository.ts.
//
// Sign-in is a session cookie set by the API (POST /api/auth/login). Requests that change
// data must also send the CSRF token from login/register (or GET /api/auth/csrf).
// Phase 3 updates this file for the current endpoints (see docs/api.md).
import type { Repository, StoredData, Habit, Settings, CheckKey } from '../types.ts';

const API_BASE = (import.meta.env.VITE_API_URL as string | undefined) ?? 'http://localhost:5050';

let csrfToken: string | null = null;

/** Called with the token from login/register, and cleared on sign-out. */
export function setCsrfToken(token: string | null): void {
  csrfToken = token;
}

/** Thrown on any non-2xx response. Exposes the server's ProblemDetails fields. */
export class ApiError extends Error {
  readonly status: number;
  readonly errors?: Record<string, string[]>;
  constructor(status: number, message: string, errors?: Record<string, string[]>) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.errors = errors;
  }
}

async function req<T>(path: string, init: RequestInit = {}): Promise<T> {
  const changesData = (init.method ?? 'GET') !== 'GET';
  const res = await fetch(`${API_BASE}${path}`, {
    ...init,
    credentials: 'include',
    headers: {
      'Content-Type': 'application/json',
      ...(changesData && csrfToken ? { 'X-CSRF-TOKEN': csrfToken } : {}),
      ...(init.headers ?? {}),
    },
  });
  if (!res.ok) throw await parseError(res);
  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}

async function parseError(res: Response): Promise<ApiError> {
  const text = await res.text().catch(() => '');
  if (!text) return new ApiError(res.status, res.statusText || `HTTP ${res.status}`);
  try {
    const body = JSON.parse(text) as {
      error?: string;
      title?: string;
      detail?: string;
      errors?: Record<string, string[]>;
    };
    const message = body.error ?? body.title ?? body.detail ?? `HTTP ${res.status}`;
    return new ApiError(res.status, message, body.errors);
  } catch {
    return new ApiError(res.status, text);
  }
}

export const apiRepository: Repository = {
  async loadAll(): Promise<StoredData> {
    const data = await req<{
      habits: Habit[] | null;
      checks: CheckKey[] | null;
      settings: Settings | null;
    }>('/api/data');
    return {
      habits: data.habits ?? [],
      checks: data.checks ?? [],
      settings: data.settings ?? null,
    };
  },

  saveHabits(habits: Habit[]): Promise<void> {
    return req<void>('/api/habits', {
      method: 'PUT',
      body: JSON.stringify({ habits }),
    });
  },

  deleteHabit(id: string): Promise<void> {
    return req<void>(`/api/habits/${encodeURIComponent(id)}`, { method: 'DELETE' });
  },

  setCheck(habitId: string, dateKey: string, done: boolean): Promise<void> {
    return req<void>(`/api/checks/${encodeURIComponent(habitId)}/${encodeURIComponent(dateKey)}`, {
      method: 'PUT',
      body: JSON.stringify({ done }),
    });
  },

  saveSettings(settings: Settings): Promise<void> {
    return req<void>('/api/settings', {
      method: 'PUT',
      body: JSON.stringify(settings),
    });
  },

  replaceAll(data): Promise<void> {
    return req<void>('/api/data', {
      method: 'PUT',
      body: JSON.stringify(data),
    });
  },
};
