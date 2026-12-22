import { useEffect, useRef, useState, type FormEvent } from 'react';
import { MONTHS } from '../lib/dates.ts';
import type { Habit, NotifState, Settings, YearMonth } from '../types.ts';
import Icon, { HABIT_ICON_CHOICES, HabitIcon, ICONS, toHabitIconName } from './Icon.tsx';

export type NewHabit = Pick<Habit, 'emoji' | 'name' | 'goal'>;

/** Chrome's install prompt event (not in the standard DOM typings). */
export interface BeforeInstallPromptEvent extends Event {
  prompt(): Promise<void>;
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>;
}

interface SettingsViewProps {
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
  onTestNotification: () => void;
  notifState: NotifState;
  installPrompt: BeforeInstallPromptEvent | null;
  onInstall: () => void;
  isStandalone: boolean;
}

const clampGoal = (g: string | number): number => Math.max(1, Math.min(31, parseInt(String(g), 10) || 31));

export default function SettingsView(props: SettingsViewProps) {
  const {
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
    onTestNotification,
    notifState,
    installPrompt,
    onInstall,
    isStandalone,
  } = props;
  const fileRef = useRef<HTMLInputElement>(null);
  const [draft, setDraft] = useState({ emoji: 'check', name: '', goal: '31' });
  const isIos = /iphone|ipad|ipod/i.test(navigator.userAgent);

  const add = (e: FormEvent) => {
    e.preventDefault();
    if (!draft.name.trim()) return;
    onAddHabit({ emoji: draft.emoji || 'check', name: draft.name.trim(), goal: clampGoal(draft.goal) });
    setDraft({ emoji: 'check', name: '', goal: '31' });
  };

  return (
    <section className="page settings">
      <h2>Settings</h2>

      <div className="card">
        <h3>My habits</h3>
        <p className="muted">Goal = how many days per month you aim to do it (31 = every day).</p>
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
          <input
            type="number"
            min="1"
            max="31"
            value={draft.goal}
            aria-label="Monthly goal"
            className="goal-input"
            onChange={(e) => setDraft({ ...draft, goal: e.target.value })}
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

        <div className="option">
          <div>
            <b>
              <Icon name="calendar" className="inline-icon" /> Calendar reminder (recommended)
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
              Notifies you at the reminder time if habits are still open. Shows while the app is open or running in the background (without
              a server, the browser can't wake a closed app).
            </p>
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
                <button className="btn ghost" onClick={() => updateSettings({ notifyEnabled: false })}>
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
          Your data is stored only on this device (in the browser's IndexedDB). Back up regularly, and use Restore to move your data to
          another phone or computer.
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
  // goal is kept as text while editing so the field can be cleared and retyped
  const [v, setV] = useState({ emoji: h.emoji, name: h.name, goal: String(h.goal) });
  const commit = () => {
    const next: Habit = { ...h, emoji: v.emoji, name: v.name.trim() || h.name, goal: clampGoal(v.goal) };
    setV({ emoji: next.emoji, name: next.name, goal: String(next.goal) });
    if (next.name !== h.name || next.goal !== h.goal || next.emoji !== h.emoji) onSave(next);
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
      <input
        type="number"
        min="1"
        max="31"
        className="goal-input"
        value={v.goal}
        aria-label="Monthly goal"
        onChange={(e) => setV({ ...v, goal: e.target.value })}
        onBlur={commit}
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
