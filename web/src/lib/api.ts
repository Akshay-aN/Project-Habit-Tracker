// Low-level client for the ASP.NET Core API.
//
// Sign-in is an HttpOnly session cookie set by the API, so requests send cookies (credentials: 'include').
// Requests that change data must also send the CSRF token in X-CSRF-TOKEN: login and register return one,
// and GET /api/auth/csrf gives one for the current sign-in (e.g. after a page reload).
// In development, Vite proxies /api to the API (see vite.config.ts), so the app and API share one origin.
import type { AuthUser, StatsReport } from '../types.ts';
import type { ResetLink } from './resetLink.ts';

const API_BASE = (import.meta.env.VITE_API_URL as string | undefined) ?? '';

let csrfToken: string | null = null;

/** Thrown on any non-2xx response. Exposes the server's problem-details fields. */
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

/** True when the session has ended (signed out elsewhere, expired, or deactivated). */
export const isSignedOutError = (e: unknown): boolean => e instanceof ApiError && e.status === 401;

/** The first field error, or the general message: suitable for showing under a form. */
export function errorText(e: unknown): string {
  if (e instanceof ApiError) {
    const first = e.errors && Object.values(e.errors)[0]?.[0];
    return first ?? e.message;
  }
  if (e instanceof TypeError) return 'Could not reach the server. Check your connection.';
  return e instanceof Error ? e.message : 'Something went wrong.';
}

export async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const method = (init.method ?? 'GET').toUpperCase();
  const changesData = method !== 'GET' && method !== 'HEAD';
  const res = await fetch(`${API_BASE}/api${path}`, {
    ...init,
    method,
    credentials: 'include',
    headers: {
      ...(init.body !== undefined ? { 'Content-Type': 'application/json' } : {}),
      ...(changesData && csrfToken ? { 'X-CSRF-TOKEN': csrfToken } : {}),
      ...(init.headers ?? {}),
    },
  });
  if (!res.ok) throw await parseError(res);
  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}

// Saves still on their way to the server. Screens that read server-side results wait for these first.
const pending = new Set<Promise<unknown>>();

export const send = <T = void>(method: string, path: string, body?: unknown): Promise<T> => {
  const p = request<T>(path, { method, body: body === undefined ? undefined : JSON.stringify(body) });
  pending.add(p);
  const done = () => pending.delete(p);
  p.then(done, done);
  return p;
};

/** Resolves once every save started so far has finished (whether it worked or not). */
export const whenSaved = (): Promise<unknown> => Promise.allSettled([...pending]);

/** Completion per habit and weekly/monthly trends, worked out on the server (GET /api/stats). */
export async function fetchStats(): Promise<StatsReport> {
  await whenSaved();
  return request<StatsReport>('/stats');
}

async function parseError(res: Response): Promise<ApiError> {
  const text = await res.text().catch(() => '');
  if (!text) return new ApiError(res.status, res.statusText || `HTTP ${res.status}`);
  try {
    const body = JSON.parse(text) as { error?: string; title?: string; detail?: string; errors?: Record<string, string[]> };
    return new ApiError(res.status, body.error ?? body.title ?? body.detail ?? `HTTP ${res.status}`, body.errors);
  } catch {
    return new ApiError(res.status, text);
  }
}

// ---------- sign-in ----------

interface AuthResult {
  user: AuthUser;
  csrfToken: string;
}

async function refreshCsrf(): Promise<void> {
  csrfToken = (await request<{ token: string }>('/auth/csrf')).token;
}

/** The signed-in user, or null when signed out. Also fetches a CSRF token for the session. */
export async function currentUser(): Promise<AuthUser | null> {
  try {
    const user = await request<AuthUser>('/auth/me');
    await refreshCsrf();
    return user;
  } catch (e) {
    if (isSignedOutError(e)) return null;
    throw e;
  }
}

async function signIn(path: string, body: unknown): Promise<AuthUser> {
  await refreshCsrf();
  const result = await send<AuthResult>('POST', path, body);
  csrfToken = result.csrfToken;
  return result.user;
}

export const login = (email: string, password: string): Promise<AuthUser> => signIn('/auth/login', { email, password, rememberMe: true });

export const register = (email: string, password: string, displayName: string): Promise<AuthUser> =>
  signIn('/auth/register', { email, password, displayName: displayName.trim() || undefined });

/** Emails a link for choosing a new password, if the address has an account. */
export async function forgotPassword(email: string): Promise<void> {
  await refreshCsrf();
  await send('POST', '/auth/forgot-password', { email });
}

/** Sets a new password with the link from that email. Ends every session of the account. */
export async function resetPassword(link: ResetLink, password: string): Promise<void> {
  await refreshCsrf();
  await send('POST', '/auth/reset-password', { ...link, password });
}

/** Changes the signed-in user's password. Other devices are signed out. */
export const changePassword = (currentPassword: string, newPassword: string): Promise<void> =>
  send('POST', '/auth/change-password', { currentPassword, newPassword });

export async function logout(allDevices = false): Promise<void> {
  try {
    await send('POST', allDevices ? '/auth/logout-all' : '/auth/logout');
  } finally {
    csrfToken = null;
  }
}
