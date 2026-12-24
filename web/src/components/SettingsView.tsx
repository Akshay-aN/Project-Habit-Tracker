import { useEffect, useRef, useState, type FormEvent } from 'react';
import { EVERY_DAY, MONTHS, WEEKDAY_SHORT, describeDays } from '../lib/dates.ts';
import { APP_VERSION } from '../lib/version.ts';
import { useConfirm } from '../lib/useConfirm.tsx';
import type { AuthUser, Habit, NotifState, Settings, YearMonth } from '../types.ts';
import ChangePassword from './ChangePassword.tsx';
import Icon, { HABIT_ICON_CHOICES, HabitIcon, ICONS, toHabitIconName } from './Icon.tsx';

export type NewHabit = Pick<Habit, 'emoji' | 'name' | 'days' | 'reminderTime'>;

/** Chrome's install prompt event (not in the standard DOM typings). */
export interface BeforeInstallPromptEvent extends Event {
  prompt(): Promise<void>;
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>;
}

interface SettingsViewProps {
  user: AuthUser;
  onSignOut: (allDevices: boolean) => void;
  onPasswordChanged: () => void;
  onSessionEnded: () => void;
  habits: Habit[];
  onSaveHabit: (h: Habit) => void;
  onAddHabit: (h: NewHabit) => void;
  onDeleteHabit: (h: Habit) => void;
  onMoveHabit: (id: string, dir: -1 | 1) => void;
  settings: Settings;
  updateSettings: (patch: Partial<Settings>) => void;
  onExport: () => void;
  onImport: (file: File) => void;
  onExportCsv: () => void;
  view: YearMonth;
  onCalendarReminder: () => void;
  onEnableNotifications: () => void;
  onDisableNotifications: () => void;
  onTestNotification: () => void;
  /** The server sends this browser's reminders; false means only the open app can. Null until known. */
  pushOn: boolean | null;
  notifState: NotifState;
  installPrompt: BeforeInstallPromptEvent | null;
  onInstall: () => void;
  isStandalone: boolean;
}

export default function SettingsView(props: SettingsViewProps) {
  const {
    user,
    onSignOut,
    onPasswordChanged,
    onSessionEnded,
    habits,
    onSaveHabit,
    onAddHabit,
    onDeleteHabit,
    onMoveHabit,
    settings,
    updateSettings,
    onExport,
    onImport,
    onExportCsv,
    view,
    onCalendarReminder,
    onEnableNotifications,
    onDisableNotifications,
    onTestNotification,
    pushOn,
    notifState,
    installPrompt,
    onInstall,
    isStandalone,
  } = props;
  const fileRef = useRef<HTMLInputElement>(null);
  const [draft, setDraft] = useState<NewHabit>({ emoji: 'check', name: '', days: [...EVERY_DAY], reminderTime: null });
  const [changingPassword, setChangingPassword] = useState(false);
  const { ask, dialog } = useConfirm();
  const signOutEverywhere = async () => {
    const ok = await ask({
      icon: 'logout',
      title: 'Sign out everywhere?',
      message: 'This signs you out on all your devices, including this one.',
      confirmLabel: 'Sign out',
      danger: true,
    });
    if (ok) onSignOut(true);
  };
  const isIos = /iphone|ipad|ipod/i.test(navigator.userAgent);

  const add = (e: FormEvent) => {
    e.preventDefault();
    if (!draft.name.trim()) return;
    onAddHabit({ emoji: draft.emoji || 'check', name: draft.name.trim(), days: draft.days, reminderTime: draft.reminderTime });
    setDraft({ emoji: 'check', name: '', days: [...EVERY_DAY], reminderTime: null });
  };

  return (
    <section className="page settings">
      <h2>Settings</h2>

      <div className="card">
        <h3>Account</h3>
        <div className="account-row">
          <p className="muted">
            Signed in as <b>{user.displayName ?? user.email}</b>
            {user.displayName && <> ({user.email})</>}
            {user.roles.includes('Admin') && <span className="pill"> Admin</span>}
          </p>
          <div className="btn-row">
            <button className="btn ghost" aria-expanded={changingPassword} onClick={() => setChangingPassword((on) => !on)}>
              Change password
            </button>
            <button className="btn ghost" onClick={() => onSignOut(false)}>
              Sign out
            </button>
            <button className="btn ghost" onClick={() => void signOutEverywhere()} title="Ends your sessions on every phone and computer">
              Sign out everywhere
            </button>
            <span className="app-version">v{APP_VERSION}</span>
          </div>
        </div>
        {changingPassword && (
          <ChangePassword
            email={user.email}
            onCancel={() => setChangingPassword(false)}
            onSessionEnded={onSessionEnded}
            onChanged={() => {
              setChangingPassword(false);
              onPasswordChanged();
            }}
          />
        )}
      </div>

      <div className="card habits-card">
        <h3>My habits</h3>
        <p className="muted">
          Pick the days each habit is for. It shows on Today only on those days, and its monthly goal is all of them. Deleting a habit hides
          it but keeps its history.
        </p>
        <p className="muted">
          Set a <Icon name="bell" className="inline-icon" /> time to be reminded of that habit by name on its days, if it isn't ticked yet.
        </p>
        {!(settings.notifyEnabled && notifState === 'granted') && habits.some((h) => h.reminderTime) && (
          <p className="warn">Your habits have reminder times, but notifications are off here. Turn them on under Reminders below.</p>
        )}
        <ul className="habit-editor">
          {habits.map((h, i) => (
            <HabitRow
              key={h.id}
              h={h}
              first={i === 0}
              last={i === habits.length - 1}
              onSave={onSaveHabit}
              onDelete={onDeleteHabit}
              onMove={onMoveHabit}
            />
          ))}
        </ul>
        <form className="habit-add" onSubmit={add}>
          <IconPicker value={draft.emoji} onChange={(emoji) => setDraft({ ...draft, emoji })} />
          <input
            placeholder="New habit, e.g. Journaling"
            value={draft.name}
            aria-label="Habit name"
            onChange={(e) => setDraft({ ...draft, name: e.target.value })}
          />
          <WeekdayPicker value={draft.days} onChange={(days) => setDraft({ ...draft, days })} />
          <ReminderTime
            value={draft.reminderTime}
            onChange={(reminderTime) => setDraft((d) => ({ ...d, reminderTime }))}
            label="Reminder time"
          />
          <button className="btn" type="submit">
            Add
          </button>
        </form>
      </div>

      <div className="card">
        <h3>Reminders</h3>
        <label className="field">
          <span>Daily reminder time</span>
          <input type="time" value={settings.reminderTime} onChange={(e) => updateSettings({ reminderTime: e.target.value || '20:00' })} />
        </label>
        <p className="muted">One reminder for everything still open. Habits with a later time of their own are left out.</p>

        <div className="option">
          <div>
            <b>
              <Icon name="calendar" className="inline-icon" /> Calendar reminder
            </b>
            <p className="muted">Adds a daily repeating event with an alert to your phone's calendar. Works even when the app is closed.</p>
          </div>
          <button className="btn" onClick={onCalendarReminder}>
            Add to calendar
          </button>
        </div>

        <div className="option">
          <div>
            <b>
              <Icon name="bell" className="inline-icon" /> App notifications
            </b>
            <p className="muted">
              Sends your habits' own reminders and the daily one, if they are still open, even when the app is closed. Turn it on once on
              each device.
            </p>
            {pushOn === false && settings.notifyEnabled && notifState === 'granted' && (
              <p className="warn">This browser can't receive reminders from the server, so they show only while the app is open.</p>
            )}
            {notifState === 'unsupported' && (
              <p className="warn">
                This browser doesn't support notifications{isIos && !isStandalone ? ' until the app is added to your Home Screen' : ''}.
              </p>
            )}
            {notifState === 'denied' && <p className="warn">Notifications are blocked. Allow them in your browser or phone settings.</p>}
          </div>
          <div className="btn-col">
            {settings.notifyEnabled && notifState === 'granted' ? (
              <>
                <button className="btn ghost" onClick={onDisableNotifications}>
                  Turn off
                </button>
                <button className="btn ghost" onClick={onTestNotification}>
                  Test
                </button>
              </>
            ) : (
              <button className="btn" disabled={notifState === 'unsupported' || notifState === 'denied'} onClick={onEnableNotifications}>
                Turn on
              </button>
            )}
          </div>
        </div>
      </div>

      <div className="card">
        <h3>Appearance</h3>
        <div className="segmented" role="radiogroup" aria-label="Theme">
          {(['system', 'light', 'dark'] as const).map((t) => (
            <button
              key={t}
              role="radio"
              aria-checked={settings.theme === t}
              className={settings.theme === t ? 'active' : ''}
              onClick={() => updateSettings({ theme: t })}
            >
              <Icon name={t === 'system' ? 'desktop' : t === 'light' ? 'sun' : 'moon'} className="inline-icon" />{' '}
              {t === 'system' ? 'Auto' : t === 'light' ? 'Light' : 'Dark'}
            </button>
          ))}
        </div>
      </div>

      <div className="card">
        <h3>Backup &amp; data</h3>
        <p className="muted">
          Your habits are saved to your account and sync across your devices. A backup file is a copy you keep yourself. Restore replaces
          everything in your account with a backup, including one from the old version of the app.
          {settings.lastBackup && (
            <>
              {' '}
              Last backup: <b>{new Date(settings.lastBackup).toLocaleDateString()}</b>.
            </>
          )}
        </p>
        <div className="btn-row">
          <button className="btn" onClick={onExport}>
            <Icon name="save" color="currentColor" className="inline-icon" /> Back up (JSON)
          </button>
          <button className="btn ghost" onClick={() => fileRef.current?.click()}>
            <Icon name="folder" className="inline-icon" /> Restore
          </button>
          <button className="btn ghost" onClick={onExportCsv}>
            <Icon name="chart" className="inline-icon" /> Export {MONTHS[view.m]} to CSV
          </button>
          <input
            ref={fileRef}
            type="file"
            accept=".json,application/json"
            hidden
            onChange={(e) => {
              const f = e.target.files?.[0];
              if (f) onImport(f);
              e.target.value = '';
            }}
          />
        </div>
      </div>

      {!isStandalone && (
        <div className="card">
          <h3>Install on your phone</h3>
          {installPrompt ? (
            <button className="btn" onClick={onInstall}>
              <Icon name="install" color="currentColor" className="inline-icon" /> Install app
            </button>
          ) : isIos ? (
            <p className="muted">
              In Safari, tap <b>Share</b> → <b>Add to Home Screen</b>. The app then opens full-screen and works offline.
            </p>
          ) : (
            <p className="muted">
              In Chrome, open the menu (<Icon name="menu" className="inline-icon" />) → <b>Add to Home screen</b> / <b>Install app</b>.
            </p>
          )}
        </div>
      )}
      {dialog}
    </section>
  );
}

interface HabitRowProps {
  h: Habit;
  first: boolean;
  last: boolean;
  onSave: (h: Habit) => void;
  onDelete: (h: Habit) => void;
  onMove: (id: string, dir: -1 | 1) => void;
}

function HabitRow({ h, first, last, onSave, onDelete, onMove }: HabitRowProps) {
  const [v, setV] = useState({ emoji: h.emoji, name: h.name });
  const commit = () => {
    const name = v.name.trim() || h.name;
    setV({ ...v, name });
    if (name !== h.name) onSave({ ...h, name });
  };
  return (
    <li>
      <IconPicker
        value={v.emoji}
        onChange={(emoji) => {
          setV({ ...v, emoji });
          if (emoji !== h.emoji) onSave({ ...h, emoji });
        }}
      />
      <input
        value={v.name}
        aria-label="Habit name"
        onChange={(e) => setV({ ...v, name: e.target.value })}
        onBlur={commit}
        onKeyDown={(e) => e.key === 'Enter' && e.currentTarget.blur()}
      />
      <WeekdayPicker value={h.days} onChange={(days) => onSave({ ...h, days })} label={`Days for ${h.name}: ${describeDays(h.days)}`} />
      <ReminderTime
        value={h.reminderTime}
        onChange={(reminderTime) => onSave({ ...h, reminderTime })}
        label={`Reminder time for ${h.name}`}
      />
      <div className="row-actions">
        <button className="icon-btn sm" disabled={first} onClick={() => onMove(h.id, -1)} aria-label="Move up">
          <Icon name="up" />
        </button>
        <button className="icon-btn sm" disabled={last} onClick={() => onMove(h.id, 1)} aria-label="Move down">
          <Icon name="down" />
        </button>
        <button className="icon-btn sm danger" onClick={() => onDelete(h)} aria-label={`Delete ${h.name}`}>
          <Icon name="trash" />
        </button>
      </div>
    </li>
  );
}

/** A habit's own reminder time, with a button to remove it. */
function ReminderTime({ value, onChange, label }: { value: string | null; onChange: (time: string | null) => void; label: string }) {
  // The browser reports every step of typing a time; only save once it has settled.
  const [typed, setTyped] = useState<string | null>(null);
  const save = useRef(onChange);
  useEffect(() => {
    save.current = onChange;
  });
  useEffect(() => {
    if (!typed) return;
    const settle = window.setTimeout(() => {
      save.current(typed);
      setTyped(null);
    }, 700);
    return () => window.clearTimeout(settle);
  }, [typed]);
  const shown = typed ?? value ?? '';
  const commit = () => {
    if (typed) onChange(typed);
    setTyped(null);
  };
  return (
    <div className={`habit-time ${shown ? 'on' : ''}`}>
      <Icon name="bell" color={shown ? undefined : 'currentColor'} />
      <input
        type="time"
        value={shown}
        aria-label={label}
        title={label}
        onChange={(e) => setTyped(e.target.value || null)}
        onBlur={commit}
        onKeyDown={(e) => e.key === 'Enter' && commit()}
      />
      {shown && (
        <button
          type="button"
          aria-label={`Remove: ${label}`}
          title="Remove reminder"
          onClick={() => {
            setTyped(null);
            onChange(null);
          }}
        >
          ×
        </button>
      )}
    </div>
  );
}

/** Seven toggle buttons, Monday first. At least one day stays selected. */
function WeekdayPicker({ value, onChange, label }: { value: number[]; onChange: (days: number[]) => void; label?: string }) {
  const toggle = (d: number) => {
    const next = value.includes(d) ? value.filter((x) => x !== d) : [...value, d].sort();
    if (next.length) onChange(next);
  };
  return (
    <div className="weekday-picker" role="group" aria-label={label ?? `Days: ${describeDays(value)}`} title={describeDays(value)}>
      {[1, 2, 3, 4, 5, 6, 0].map((d) => (
        <button key={d} type="button" aria-pressed={value.includes(d)} aria-label={WEEKDAY_SHORT[d]} onClick={() => toggle(d)}>
          {WEEKDAY_SHORT[d][0]}
        </button>
      ))}
    </div>
  );
}

/** Button showing the habit's icon; opens a grid of icons to choose from. */
function IconPicker({ value, onChange }: { value: string; onChange: (name: string) => void }) {
  const [open, setOpen] = useState(false);
  const ref = useRef<HTMLDivElement>(null);
  const current = toHabitIconName(value);

  useEffect(() => {
    if (!open) return;
    const onDown = (e: PointerEvent) => {
      if (!ref.current?.contains(e.target as Node)) setOpen(false);
    };
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && setOpen(false);
    document.addEventListener('pointerdown', onDown);
    document.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('pointerdown', onDown);
      document.removeEventListener('keydown', onKey);
    };
  }, [open]);

  return (
    <div className="icon-picker" ref={ref}>
      <button
        type="button"
        className="icon-picker-btn"
        aria-label="Choose icon"
        aria-haspopup="true"
        aria-expanded={open}
        onClick={() => setOpen((o) => !o)}
      >
        <HabitIcon value={value} />
      </button>
      {open && (
        <div className="icon-picker-pop" role="listbox" aria-label="Habit icons">
          {HABIT_ICON_CHOICES.map((name) => (
            <button
              key={name}
              type="button"
              role="option"
              aria-selected={current === name}
              title={ICONS[name].label}
              aria-label={ICONS[name].label}
              className={current === name ? 'active' : ''}
              onClick={() => {
                onChange(name);
                setOpen(false);
              }}
            >
              <Icon name={name} />
            </button>
          ))}
        </div>
      )}
    </div>
  );
}
