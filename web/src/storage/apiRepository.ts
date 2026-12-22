// Cloud-backed storage talking to the ASP.NET Core API (HabitTracker.Api).
// Implements the same `Repository` interface as indexedDbRepository, so the UI
// is agnostic to which one is active — swap the export in repository.ts.
//
// Access tokens come from Auth0; AuthGate calls setTokenGetter() once the
// user signs in. Until it does, requests go out without Authorization and
// the API will respond 401 (handled by the gate).
import type { Repository, StoredData, Habit, Settings, CheckKey } from '../types.ts';

const API_BASE = (import.meta.env.VITE_API_URL as string | undefined) ?? 'http://localhost:5050';

type TokenGetter = () => Promise<string | null>;
let getAccessToken: TokenGetter = async () => null;

/** AuthGate wires the Auth0 access-token fetcher into the fetch layer. */
export function setTokenGetter(fn: TokenGetter): void {
  getAccessToken = fn;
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
  const token = await getAccessToken().catch(() => null);
  const res = await fetch(`${API_BASE}${path}`, {
    ...init,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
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
