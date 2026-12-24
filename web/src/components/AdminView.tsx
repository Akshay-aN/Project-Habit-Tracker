import { useCallback, useEffect, useState, type FormEvent } from 'react';
import * as admin from '../lib/admin.ts';
import { errorText, isSignedOutError } from '../lib/api.ts';
import { MONTHS, describeDays } from '../lib/dates.ts';
import { useConfirm } from '../lib/useConfirm.tsx';
import { STREAK_MILESTONES } from '../lib/stats.ts';
import BarTrend, { type BarPoint } from './BarTrend.tsx';
import Icon, { HabitIcon } from './Icon.tsx';
import type { AdminDashboard, AdminUser, AdminUserDetail, AuthUser, Tally } from '../types.ts';

interface AdminViewProps {
  me: AuthUser;
  onSessionEnded: () => void;
}

type Section = 'dashboard' | 'users';

// ---------- helpers ----------

const pct = (t: Tally) => (t.completion === null ? '–' : `${Math.round(t.completion * 100)}%`);
const nameOf = (u: { email: string; displayName: string | null }) => u.displayName ?? u.email;

function shortDate(iso: string | null): string {
  if (!iso) return '–';
  const [y, m, d] = iso.slice(0, 10).split('-').map(Number);
  return `${d} ${MONTHS[m - 1].slice(0, 3)} ${y}`;
}

// Same names as the Badges page (lib/stats.ts computeBadges).
const GLOBAL_BADGES: Record<string, string> = {
  'first-check': 'First Step',
  'checks-50': 'Half Century',
  'checks-100': 'Century',
  'checks-500': 'Champion',
  'perfect-day': 'Perfect Day',
  'perfect-week': 'Perfect Week',
  'perfect-month': 'Perfect Month',
};

function badgeName(id: string, group: string, habitName: (id: string) => string): string {
  if (GLOBAL_BADGES[id]) return GLOBAL_BADGES[id];
  const days = Number(id.slice(id.lastIndexOf('-') + 1));
  const ms = STREAK_MILESTONES.find((m) => m.days === days);
  return `${habitName(group)}: ${days}-day streak${ms ? ` (${ms.name})` : ''}`;
}

/** Loads data when the component opens and on reload(). A 401 means the admin's own session ended. */
function useLoad<T>(load: () => Promise<T>, onSessionEnded: () => void) {
  const [count, setCount] = useState(0);
  const [state, setState] = useState<{ data: T | null; error: string | null }>({ data: null, error: null });
  useEffect(() => {
    let cancelled = false;
    load()
      .then((data) => !cancelled && setState({ data, error: null }))
      .catch((e: unknown) => {
        if (cancelled) return;
        if (isSignedOutError(e)) onSessionEnded();
        else setState((s) => ({ data: s.data, error: errorText(e) }));
      });
    return () => {
      cancelled = true;
    };
  }, [load, count, onSessionEnded]);
  const reload = useCallback(() => setCount((n) => n + 1), []);
  return { ...state, reload };
}

// ---------- page ----------

export default function AdminView({ me, onSessionEnded }: AdminViewProps) {
  const [section, setSection] = useState<Section>('dashboard');
  const [selected, setSelected] = useState<string | null>(null);

  return (
    <section className="page">
      <div className="page-head">
        <h2>Admin</h2>
        <div className="segmented" role="tablist" aria-label="Admin sections">
          {(
            [
              ['dashboard', 'chart', 'Progress dashboard'],
              ['users', 'users', 'Users'],
            ] as const
          ).map(([id, icon, label]) => (
            <button
              key={id}
              role="tab"
              aria-selected={section === id && !selected}
              className={section === id && !selected ? 'active' : ''}
              onClick={() => {
                setSection(id);
                setSelected(null);
              }}
            >
              <Icon name={icon} className="inline-icon" /> {label}
            </button>
          ))}
        </div>
      </div>

      {selected ? (
        <UserDetail key={selected} id={selected} onBack={() => setSelected(null)} onSessionEnded={onSessionEnded} />
      ) : section === 'dashboard' ? (
        <Dashboard onOpen={setSelected} onSessionEnded={onSessionEnded} />
      ) : (
        <Users me={me} onOpen={setSelected} onSessionEnded={onSessionEnded} />
      )}
    </section>
  );
}

// ---------- User Progress Dashboard ----------

function Dashboard({ onOpen, onSessionEnded }: { onOpen: (id: string) => void; onSessionEnded: () => void }) {
  const { data, error } = useLoad<AdminDashboard>(admin.dashboard, onSessionEnded);
  if (!data) return <p className="muted">{error ? `Couldn't load the dashboard: ${error}` : 'Loading…'}</p>;
  const u = data.usage;
  const maxTicks = Math.max(1, ...u.last30Days.map((d) => d.ticks));

  return (
    <>
      <div className="stat-cards">
        <div className="stat-card c1">
          <span>Users</span>
          <b>{u.users}</b>
          <small>
            {u.admins} admin{u.admins === 1 ? '' : 's'}
            {u.deactivated ? `, ${u.deactivated} deactivated` : ''}
          </small>
        </div>
        <div className="stat-card c2">
          <span>Active (last 7 days)</span>
          <b>{u.activeUsersLast7Days}</b>
          <small>ticked at least once</small>
        </div>
        <div className="stat-card c3">
          <span>New (last 30 days)</span>
          <b>{u.newUsersLast30Days}</b>
          <small>accounts created</small>
        </div>
        <div className="stat-card c4">
          <span>Ticks</span>
          <b>{u.ticks}</b>
          <small>{u.habits} active habits</small>
        </div>
      </div>

      <div className="card">
        <h3>Ticks per day</h3>
        <p className="muted small">All users, last 30 days (UTC dates).</p>
        <div className="count-bars" role="img" aria-label="Ticks per day for the last 30 days">
          {u.last30Days.map((d) => (
            <span
              key={d.date}
              style={{ height: `${(d.ticks / maxTicks) * 100}%` }}
              title={`${shortDate(d.date)}: ${d.ticks} tick${d.ticks === 1 ? '' : 's'} by ${d.users} user${d.users === 1 ? '' : 's'}`}
            />
          ))}
        </div>
      </div>

      <div className="card">
        <h3>Each user's progress</h3>
        <p className="muted small">Completion is scheduled days done, up to each user's today. Select a user for details.</p>
        <div className="table-scroll">
          <table className="stats-table admin-table">
            <thead>
              <tr>
                <th>User</th>
                <th>Habits</th>
                <th title="Scheduled days done since each habit started">All time</th>
                <th>This month</th>
                <th title="Longest streak still going">Streak</th>
                <th title="Perfect-day streak">Perfect</th>
                <th>Badges</th>
                <th>Ticks (30 days)</th>
                <th>Last tick</th>
              </tr>
            </thead>
            <tbody>
              {data.users.map((r) => (
                <tr key={r.id} className="clickable" onClick={() => onOpen(r.id)}>
                  <td>
                    <button className="link" onClick={() => onOpen(r.id)}>
                      {nameOf(r)}
                    </button>
                    {r.displayName && <small className="muted block">{r.email}</small>}
                    {r.deactivated && <span className="pill bad">Deactivated</span>}
                  </td>
                  <td>{r.habits}</td>
                  <td>{pct(r.allTime)}</td>
                  <td>{pct(r.thisMonth)}</td>
                  <td>
                    {r.bestCurrentStreak ? (
                      <>
                        <Icon name="fire" className="inline-icon" /> {r.bestCurrentStreak}
                      </>
                    ) : (
                      '–'
                    )}
                  </td>
                  <td>{r.perfectDayStreak || '–'}</td>
                  <td>
                    {r.badgesEarned}/{r.badgesTotal}
                  </td>
                  <td>{r.ticksLast30Days}</td>
                  <td>{shortDate(r.lastTick)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </>
  );
}

// ---------- User Management ----------

type Editing = { kind: 'edit'; id: string; email: string; displayName: string } | { kind: 'password'; id: string; password: string };

function Users({ me, onOpen, onSessionEnded }: { me: AuthUser; onOpen: (id: string) => void; onSessionEnded: () => void }) {
  const { data, error, reload } = useLoad<AdminUser[]>(admin.listUsers, onSessionEnded);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null);
  const [editing, setEditing] = useState<Editing | null>(null);
  const [draft, setDraft] = useState({ email: '', displayName: '', password: '', admin: false });

  /** Runs one change, then reloads the list. Errors are shown above the table. */
  const run = async (action: () => Promise<unknown>, done: string) => {
    setBusy(true);
    setMessage(null);
    try {
      await action();
      setMessage({ ok: true, text: done });
      setEditing(null);
      reload();
      return true;
    } catch (e) {
      if (isSignedOutError(e)) onSessionEnded();
      else setMessage({ ok: false, text: errorText(e) });
      return false;
    } finally {
      setBusy(false);
    }
  };

  const { ask, dialog } = useConfirm();
  const changeRole = async (u: AdminUser, makeAdmin: boolean) => {
    const ok = await ask(
      makeAdmin
        ? {
            icon: 'admin',
            title: 'Make this user an admin?',
            message: `${u.email} will be able to manage every user, including you.`,
            confirmLabel: 'Make admin',
          }
        : {
            icon: 'admin',
            title: 'Remove admin?',
            message: `${u.email} is signed out and becomes a normal user.`,
            confirmLabel: 'Remove admin',
            danger: true,
          }
    );
    if (ok) await run(() => admin.setAdmin(u.id, makeAdmin), makeAdmin ? 'Now an admin' : 'Admin role removed');
  };
  const deactivate = async (u: AdminUser) => {
    const ok = await ask({
      icon: 'lock',
      title: 'Deactivate this user?',
      message: `${u.email} is signed out everywhere and can't sign in until reactivated.`,
      confirmLabel: 'Deactivate',
      danger: true,
    });
    if (ok) await run(() => admin.deactivate(u.id), 'Deactivated');
  };
  const deleteUser = async (u: AdminUser) => {
    const ok = await ask({
      icon: 'trash',
      title: 'Permanently delete this user?',
      message: `This deletes ${u.email} and all their habits and history. It can't be undone.`,
      confirmLabel: 'Delete',
      danger: true,
    });
    if (ok) await run(() => admin.deleteUser(u.id), `Deleted ${u.email}`);
  };

  const add = async (e: FormEvent) => {
    e.preventDefault();
    const ok = await run(() => admin.createUser({ ...draft, email: draft.email.trim() }), `Added ${draft.email.trim()}`);
    if (ok) setDraft({ email: '', displayName: '', password: '', admin: false });
  };

  const saveEdit = (e: FormEvent) => {
    e.preventDefault();
    if (editing?.kind === 'edit')
      void run(() => admin.updateUser(editing.id, { email: editing.email.trim(), displayName: editing.displayName }), 'Saved');
    if (editing?.kind === 'password')
      void run(
        () => admin.resetPassword(editing.id, editing.password),
        'Password changed. Their sessions were ended; tell them the new one.'
      );
  };

  if (!data) return <p className="muted">{error ? `Couldn't load users: ${error}` : 'Loading…'}</p>;

  return (
    <>
      {dialog}
      <div className="card">
        <h3>Add a user</h3>
        <form className="admin-form" onSubmit={(e) => void add(e)}>
          <label className="auth-field">
            <span>Email</span>
            <input type="email" required value={draft.email} onChange={(e) => setDraft({ ...draft, email: e.target.value })} />
          </label>
          <label className="auth-field">
            <span>Name (optional)</span>
            <input maxLength={100} value={draft.displayName} onChange={(e) => setDraft({ ...draft, displayName: e.target.value })} />
          </label>
          <label className="auth-field">
            <span>Password</span>
            <input
              type="password"
              required
              minLength={8}
              autoComplete="new-password"
              value={draft.password}
              onChange={(e) => setDraft({ ...draft, password: e.target.value })}
            />
          </label>
          <label className="check-field">
            <input type="checkbox" checked={draft.admin} onChange={(e) => setDraft({ ...draft, admin: e.target.checked })} /> Admin
          </label>
          <button className="btn" type="submit" disabled={busy}>
            Add user
          </button>
        </form>
        <p className="muted small">At least 8 characters, with a letter and a number. Tell the user their password.</p>
      </div>

      {(message || error) && (
        <p className={message?.ok ? 'admin-msg ok' : 'admin-msg bad'} role="status">
          {message?.text ?? error}
        </p>
      )}

      <div className="card">
        <h3>Users ({data.length})</h3>
        <div className="table-scroll">
          <table className="stats-table admin-table">
            <thead>
              <tr>
                <th>User</th>
                <th>Role</th>
                <th>Status</th>
                <th>Habits</th>
                <th>Ticks</th>
                <th>Joined</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {data.map((u) => {
                const self = u.id === me.id;
                const isAdmin = u.roles.includes('Admin');
                const editingThis = editing?.id === u.id ? editing : null;
                return (
                  <tr key={u.id}>
                    <td>
                      <button className="link" onClick={() => onOpen(u.id)}>
                        {nameOf(u)}
                      </button>
                      {u.displayName && <small className="muted block">{u.email}</small>}
                      {self && <small className="muted block">(you)</small>}
                      {editingThis && (
                        <form className="admin-inline" onSubmit={saveEdit}>
                          {editingThis.kind === 'edit' ? (
                            <>
                              <input
                                type="email"
                                required
                                aria-label="Email"
                                value={editingThis.email}
                                onChange={(e) => setEditing({ ...editingThis, email: e.target.value })}
                              />
                              <input
                                aria-label="Name"
                                placeholder="Name"
                                maxLength={100}
                                value={editingThis.displayName}
                                onChange={(e) => setEditing({ ...editingThis, displayName: e.target.value })}
                              />
                            </>
                          ) : (
                            <input
                              type="password"
                              required
                              minLength={8}
                              autoComplete="new-password"
                              aria-label="New password"
                              placeholder="New password"
                              value={editingThis.password}
                              onChange={(e) => setEditing({ ...editingThis, password: e.target.value })}
                            />
                          )}
                          <button className="btn small" type="submit" disabled={busy}>
                            Save
                          </button>
                          <button className="btn small ghost" type="button" onClick={() => setEditing(null)}>
                            Cancel
                          </button>
                        </form>
                      )}
                    </td>
                    <td>{isAdmin ? <span className="pill">Admin</span> : 'User'}</td>
                    <td>
                      {u.deactivated ? (
                        <span className="pill bad">Deactivated</span>
                      ) : u.lockedUntil ? (
                        <span
                          className="pill warn"
                          title={`Too many wrong passwords. Locked until ${new Date(u.lockedUntil).toLocaleTimeString()}`}
                        >
                          Locked
                        </span>
                      ) : (
                        'Active'
                      )}
                      {!u.deactivated && (
                        <small className="muted block">
                          {u.sessions} session{u.sessions === 1 ? '' : 's'}
                        </small>
                      )}
                    </td>
                    <td>{u.habits}</td>
                    <td>
                      {u.ticks}
                      {u.lastTick && <small className="muted block">last {shortDate(u.lastTick)}</small>}
                    </td>
                    <td>{shortDate(u.createdAt)}</td>
                    <td>
                      <div className="admin-actions">
                        <button
                          className="btn small ghost"
                          disabled={busy}
                          onClick={() => setEditing({ kind: 'edit', id: u.id, email: u.email, displayName: u.displayName ?? '' })}
                        >
                          Edit
                        </button>
                        <button
                          className="btn small ghost"
                          disabled={busy}
                          onClick={() => setEditing({ kind: 'password', id: u.id, password: '' })}
                        >
                          Reset password
                        </button>
                        <button
                          className="btn small ghost"
                          disabled={busy || (self && isAdmin)}
                          title={self ? "You can't remove your own Admin role" : undefined}
                          onClick={() => void changeRole(u, !isAdmin)}
                        >
                          {isAdmin ? 'Remove admin' : 'Make admin'}
                        </button>
                        {u.deactivated || u.lockedUntil ? (
                          <button
                            className="btn small ghost"
                            disabled={busy}
                            onClick={() => void run(() => admin.activate(u.id), 'Reactivated')}
                          >
                            {u.deactivated ? 'Reactivate' : 'Unlock'}
                          </button>
                        ) : (
                          <button
                            className="btn small ghost"
                            disabled={busy || self}
                            title={self ? "You can't deactivate yourself" : undefined}
                            onClick={() => void deactivate(u)}
                          >
                            Deactivate
                          </button>
                        )}
                        <button
                          className="btn small ghost danger-text"
                          disabled={busy || self}
                          title={self ? "You can't delete yourself" : undefined}
                          onClick={() => void deleteUser(u)}
                        >
                          Delete
                        </button>
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      </div>
    </>
  );
}

// ---------- One user's details ----------

function UserDetail({ id, onBack, onSessionEnded }: { id: string; onBack: () => void; onSessionEnded: () => void }) {
  const load = useCallback(() => admin.userDetail(id), [id]);
  const { data, error } = useLoad<AdminUserDetail>(load, onSessionEnded);

  const back = (
    <button className="link" onClick={onBack}>
      <Icon name="prev" className="inline-icon" /> Back
    </button>
  );
  if (!data)
    return (
      <>
        {back}
        <p className="muted">{error ? `Couldn't load this user: ${error}` : 'Loading…'}</p>
      </>
    );

  const { user, habits, progress, stats } = data;
  const habitName = (hid: string) => habits.find((h) => h.id === hid)?.name ?? hid;
  const streak = new Map(progress.habits.map((h) => [h.id, h]));
  const completion = new Map(stats.habits.map((h) => [h.id, h]));
  const earned = progress.badges.filter((b) => b.earned);
  const weekPoints: BarPoint[] = stats.weeks.map((w, i) => {
    const [y, m, d] = w.period.split('-').map(Number);
    return {
      label: `${d} ${MONTHS[m - 1].slice(0, 3)}`,
      title: `Week of ${d} ${MONTHS[m - 1].slice(0, 3)} ${y}`,
      tally: w.tally,
      current: i === stats.weeks.length - 1,
    };
  });
  const monthPoints: BarPoint[] = stats.months.map((mo, i) => {
    const [y, m] = mo.period.split('-').map(Number);
    return { label: MONTHS[m - 1].slice(0, 3), title: `${MONTHS[m - 1]} ${y}`, tally: mo.tally, current: i === stats.months.length - 1 };
  });

  return (
    <>
      {back}
      <div className="card">
        <h3>
          {nameOf(user)} {user.roles.includes('Admin') && <span className="pill">Admin</span>}{' '}
          {user.deactivated && <span className="pill bad">Deactivated</span>}
        </h3>
        <p className="muted">
          {user.email} · joined {shortDate(user.createdAt)} · {user.sessions} active session{user.sessions === 1 ? '' : 's'} · their today
          is {shortDate(progress.today)}
        </p>
      </div>

      <div className="stat-cards">
        <div className="stat-card c1">
          <span>All-time completion</span>
          <b>{pct(stats.allTime)}</b>
          <small>
            {stats.allTime.done} of {stats.allTime.scheduled} scheduled
          </small>
        </div>
        <div className="stat-card c2">
          <span>Ticks</span>
          <b>{progress.totalTicks}</b>
          <small>{progress.perfectDays} perfect days</small>
        </div>
        <div className="stat-card c3">
          <span>Perfect-day streak</span>
          <b>{progress.perfectStreak.current}</b>
          <small>best {progress.perfectStreak.best}</small>
        </div>
        <div className="stat-card c4">
          <span>Badges</span>
          <b>
            {earned.length}/{progress.badges.length}
          </b>
        </div>
      </div>

      <div className="two-col">
        <div className="card">
          <h3>Weekly trend</h3>
          <BarTrend label="Completion per week" points={weekPoints} />
        </div>
        <div className="card">
          <h3>Monthly trend</h3>
          <BarTrend label="Completion per month" points={monthPoints} />
        </div>
      </div>

      <div className="card">
        <h3>Habits</h3>
        {!habits.length && <p className="muted">No habits yet.</p>}
        {habits.length > 0 && (
          <div className="table-scroll">
            <table className="stats-table">
              <thead>
                <tr>
                  <th>Habit</th>
                  <th>Days</th>
                  <th>All time</th>
                  <th>This month</th>
                  <th>Streak</th>
                  <th>Best</th>
                </tr>
              </thead>
              <tbody>
                {habits.map((h) => {
                  const s = streak.get(h.id);
                  const c = completion.get(h.id);
                  return (
                    <tr key={h.id} className={h.archivedAt ? 'archived' : ''}>
                      <td>
                        <HabitIcon value={h.emoji} className="inline-icon" /> {h.name}
                        {h.archivedAt && <small className="muted block">deleted {shortDate(h.archivedAt)}</small>}
                      </td>
                      <td>{describeDays(h.days)}</td>
                      <td>{c ? pct(c.allTime) : '–'}</td>
                      <td>{c ? pct(c.thisMonth) : '–'}</td>
                      <td>{s?.current || '–'}</td>
                      <td>{s?.best ?? '–'}</td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>

      <div className="card">
        <h3>Badges earned</h3>
        {earned.length ? (
          <ul className="admin-badges">
            {earned.map((b) => (
              <li key={b.id}>
                <Icon name="medal" className="inline-icon" /> {badgeName(b.id, b.group, habitName)}
              </li>
            ))}
          </ul>
        ) : (
          <p className="muted">None yet.</p>
        )}
      </div>
    </>
  );
}
