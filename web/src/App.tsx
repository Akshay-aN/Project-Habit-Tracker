import { useCallback, useEffect, useMemo, useRef, useState, type PointerEvent as ReactPointerEvent } from 'react';
import { repo, buildBackup, parseBackup } from './storage/repository.ts';
import { errorText, isSignedOutError } from './lib/api.ts';
import { toKey, daysInMonth, EVERY_DAY } from './lib/dates.ts';
import { buildByHabit, computeBadges, perfectDays, streakInfo } from './lib/stats.ts';
import { dailyLeft, dueHabits, handledToday, markHandled, minutesOf, onByDefault } from './lib/reminders.ts';
import { registerPush, removePush, sendTestPush } from './lib/push.ts';
import { APP_VERSION } from './lib/version.ts';
import { useConfirm } from './lib/useConfirm.tsx';
import { downloadFile, buildReminderIcs, buildMonthCsv } from './lib/files.ts';
import TodayView from './components/TodayView.tsx';
import MonthView from './components/MonthView.tsx';
import StatsView from './components/StatsView.tsx';
import BadgesView from './components/BadgesView.tsx';
import SettingsView, { type BeforeInstallPromptEvent, type NewHabit } from './components/SettingsView.tsx';
import Celebration from './components/Celebration.tsx';
import AdminView from './components/AdminView.tsx';
import Icon, { type IconName } from './components/Icon.tsx';
import type { AuthUser, ByHabit, CheckKey, Habit, NotifState, Settings, StoredData, YearMonth } from './types.ts';

const DEFAULT_HABITS: Habit[] = (
  [
    ['workout', 'Workout Daily'],
    ['work', '4 Hour Work'],
    ['reading', 'Reading'],
    ['no-phone', 'Screen Time Control'],
    ['diet', 'Healthy Diet'],
    ['water', 'Water Intake'],
    ['meditation', 'Meditation'],
    ['learning', 'Skill Learning'],
    ['planning', 'Planning'],
    ['sleep', 'Sleep'],
  ] as const
).map(([emoji, name], i) => ({ id: `h${i + 1}`, emoji, name, days: [...EVERY_DAY], order: i, archivedAt: null, reminderTime: null }));

const DEFAULT_SETTINGS: Settings = {
  seeded: false,
  theme: 'system',
  reminderTime: '20:00',
  notifyEnabled: true,
  notifyDefaulted: false,
  lastNotified: null,
  lastBackup: null,
  seenBadges: null,
  sidebarCollapsed: null,
};

type TabId = 'today' | 'month' | 'stats' | 'badges' | 'settings' | 'admin';
const TABS: { id: TabId; icon: IconName; label: string }[] = [
  { id: 'today', icon: 'today', label: 'Today' },
  { id: 'month', icon: 'month', label: 'Month' },
  { id: 'stats', icon: 'stats', label: 'Stats' },
  { id: 'badges', icon: 'badges', label: 'Badges' },
  { id: 'settings', icon: 'settings', label: 'Settings' },
];
const ADMIN_TAB = { id: 'admin', icon: 'admin', label: 'Admin' } as const;

function useToday(): string {
  const [k, setK] = useState(() => toKey(new Date()));
  useEffect(() => {
    const update = () => setK(toKey(new Date()));
    const id = setInterval(update, 30000);
    document.addEventListener('visibilitychange', update);
    return () => {
      clearInterval(id);
      document.removeEventListener('visibilitychange', update);
    };
  }, []);
  return k;
}

function useMedia(q: string): boolean {
  const [on, setOn] = useState(() => window.matchMedia(q).matches);
  useEffect(() => {
    const mq = window.matchMedia(q);
    const fn = () => setOn(mq.matches);
    mq.addEventListener('change', fn);
    return () => mq.removeEventListener('change', fn);
  }, [q]);
  return on;
}

const notifSupported = (): boolean => 'Notification' in window;
const permissionNow = (): NotifState => (notifSupported() ? Notification.permission : 'unsupported');
/** Set in this browser when the user answers "Not now" to the notification banner. */
const BANNER_CLOSED = 'notification-banner-closed';

async function showNotification(title: string, body: string, tag = 'habit-reminder'): Promise<void> {
  const reg = await navigator.serviceWorker?.getRegistration();
  const opts: NotificationOptions = { body, icon: './icon-192.png', badge: './icon-192.png', tag };
  if (reg) await reg.showNotification(title, opts);
  else new Notification(title, opts);
}

const byOrder = (a: Habit, b: Habit) => a.order - b.order;
const browserTimeZone = (): string | null => Intl.DateTimeFormat().resolvedOptions().timeZone || null;

/**
 * Loads the account's data. A brand-new account gets the starter habits. On the first run, badges
 * already earned are recorded as seen, so old progress doesn't trigger a flood of celebrations.
 */
async function loadAccount(): Promise<{ habits: Habit[]; checks: CheckKey[]; settings: Settings }> {
  const data: StoredData = await repo.loadAll();
  let settings: Settings = { ...DEFAULT_SETTINGS, ...(data.settings ?? {}) };
  settings = onByDefault(settings, permissionNow());
  let habits = data.habits;

  if (!settings.seeded && habits.length === 0) {
    habits = DEFAULT_HABITS;
    settings = { ...settings, seeded: true };
    await repo.replaceAll({ habits, checks: data.checks, settings });
  }

  if (settings.seenBadges === null) {
    const active = habits.filter((h) => !h.archivedAt);
    const byHabit = buildByHabit(data.checks);
    const earned = computeBadges(active, byHabit, data.checks.length, perfectDays(active, byHabit), toKey(new Date()))
      .filter((b) => b.earned)
      .map((b) => b.id);
    settings = { ...settings, seenBadges: earned };
  }

  // "Today" on the server follows the user's time zone, so keep it in step with this device.
  const tz = browserTimeZone();
  if (tz && tz !== data.timeZone) repo.saveTimeZone(tz).catch(console.error);

  return { habits: [...habits].sort(byOrder), checks: data.checks, settings };
}

interface AppProps {
  user: AuthUser;
  onSignOut: (allDevices: boolean) => void;
  /** Called when the API says the session is gone (expired, signed out elsewhere, deactivated). */
  onSessionEnded: () => void;
}

export default function App({ user, onSignOut, onSessionEnded }: AppProps) {
  const [loaded, setLoaded] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [loadCount, setLoadCount] = useState(0);
  /** All habits, archived ones included (they're kept for history and backups). */
  const [allHabits, setAllHabits] = useState<Habit[]>([]);
  const [checks, setChecks] = useState<Set<CheckKey>>(() => new Set());
  const [settings, setSettings] = useState<Settings>(DEFAULT_SETTINGS);
  const [tab, setTab] = useState<TabId>('today');
  const { ask, dialog } = useConfirm();
  const [toast, setToast] = useState<string | null>(null);
  const [installPrompt, setInstallPrompt] = useState<BeforeInstallPromptEvent | null>(null);
  const [notifState, setNotifState] = useState<NotifState>(permissionNow);
  const [bannerClosed, setBannerClosed] = useState(() => localStorage.getItem(BANNER_CLOSED) !== null);
  /** Whether the server sends this browser's reminders. Null until known. */
  const [pushOn, setPushOn] = useState<boolean | null>(null);
  const todayKey = useToday();
  const [view, setView] = useState<YearMonth>(() => {
    const d = new Date();
    return { y: d.getFullYear(), m: d.getMonth() };
  });
  const wide = useMedia('(min-width: 1240px)');
  const prefersDark = useMedia('(prefers-color-scheme: dark)');
  const largeScreen = useMedia('(min-width: 1100px)');
  const standaloneMedia = useMedia('(display-mode: standalone)');
  const isStandalone = standaloneMedia || (navigator as Navigator & { standalone?: boolean }).standalone === true;

  const flash = useCallback((msg: string) => {
    setToast(msg);
    setTimeout(() => setToast(null), 2600);
  }, []);

  // ---------- load (again after a failed save, so the screen matches the server) ----------
  useEffect(() => {
    let cancelled = false;
    loadAccount()
      .then(({ habits, checks: cs, settings: s }) => {
        if (cancelled) return;
        setAllHabits(habits);
        setChecks(new Set(cs));
        setSettings(s);
        setLoaded(true);
      })
      .catch((e: unknown) => {
        if (cancelled) return;
        if (isSignedOutError(e)) onSessionEnded();
        else setError(errorText(e));
      });
    return () => {
      cancelled = true;
    };
  }, [loadCount, onSessionEnded]);

  /** Changes show on screen at once; if the server then refuses one, reload the truth from the server. */
  const saveFailed = useCallback(
    (e: unknown) => {
      console.error(e);
      if (isSignedOutError(e)) {
        onSessionEnded();
        return;
      }
      flash(`Couldn't save: ${errorText(e)}`);
      setLoadCount((n) => n + 1);
    },
    [flash, onSessionEnded]
  );

  useEffect(() => {
    if (loaded) repo.saveSettings(settings).catch(saveFailed);
  }, [settings, loaded, saveFailed]);

  const updateSettings = useCallback((patch: Partial<Settings>) => setSettings((s) => ({ ...s, ...patch })), []);

  // ---------- theme ----------
  const dark = settings.theme === 'dark' || (settings.theme === 'system' && prefersDark);
  useEffect(() => {
    document.documentElement.dataset.theme = dark ? 'dark' : 'light';
    document.querySelector('meta[name="theme-color"]')?.setAttribute('content', dark ? '#1a1f29' : '#15803d');
  }, [dark]);

  // ---------- desktop sidebar ----------
  // Pinned state comes from settings (default: expanded on large screens). While collapsed, hovering with a
  // mouse "peeks" it open over the content; after clicking Collapse, peeking waits until the pointer leaves.
  const sidebarCollapsed = settings.sidebarCollapsed ?? !largeScreen;
  const [peek, setPeek] = useState(false);
  const [peekBlocked, setPeekBlocked] = useState(false);
  const peekTimer = useRef<number | undefined>(undefined);
  const onSidebarEnter = (e: ReactPointerEvent) => {
    if (e.pointerType !== 'mouse' || peekBlocked) return;
    window.clearTimeout(peekTimer.current);
    peekTimer.current = window.setTimeout(() => setPeek(true), 120);
  };
  const onSidebarLeave = () => {
    window.clearTimeout(peekTimer.current);
    setPeek(false);
    setPeekBlocked(false);
  };
  useEffect(() => () => window.clearTimeout(peekTimer.current), []);
  const toggleSidebar = () => {
    const next = !sidebarCollapsed;
    updateSettings({ sidebarCollapsed: next });
    setPeek(false);
    setPeekBlocked(next);
  };

  // ---------- install prompt (Android / desktop Chrome) ----------
  useEffect(() => {
    const fn = (e: Event) => {
      e.preventDefault();
      setInstallPrompt(e as BeforeInstallPromptEvent);
    };
    window.addEventListener('beforeinstallprompt', fn);
    return () => window.removeEventListener('beforeinstallprompt', fn);
  }, []);

  // ---------- derived data ----------
  const habits = useMemo(() => allHabits.filter((h) => !h.archivedAt), [allHabits]);
  const byHabit = useMemo(() => buildByHabit(checks), [checks]);
  const perfect = useMemo(() => perfectDays(habits, byHabit), [habits, byHabit]);
  const perfectStreak = useMemo(() => streakInfo(perfect, todayKey).current, [perfect, todayKey]);
  const badges = useMemo(
    () => computeBadges(habits, byHabit, checks.size, perfect, todayKey),
    [habits, byHabit, checks, perfect, todayKey]
  );
  const seen = useMemo(() => new Set(settings.seenBadges ?? []), [settings.seenBadges]);
  // Newly earned badges wait here for their celebration; closing one marks it as seen.
  const fresh = useMemo(() => badges.filter((b) => b.earned && !seen.has(b.id)), [badges, seen]);
  const closeCelebration = () => {
    if (fresh.length) updateSettings({ seenBadges: [...seen, fresh[0].id] });
  };

  // ---------- reminders from the server ----------
  const wantsPush = loaded && settings.notifyEnabled && notifState === 'granted';
  useEffect(() => {
    if (!wantsPush) return;
    let cancelled = false;
    // Some browsers and networks never answer: use the in-app reminders until push connects.
    const slow = window.setTimeout(() => setPushOn((on) => on ?? false), 20000);
    registerPush()
      .catch((e: unknown) => {
        console.error(e);
        return false;
      })
      .then((on) => {
        window.clearTimeout(slow);
        if (!cancelled) setPushOn(on);
      });
    return () => {
      cancelled = true;
      window.clearTimeout(slow);
    };
  }, [wantsPush]);

  // ---------- reminders without push: only while the app is open or in the background ----------
  const live = useRef<{ settings: Settings; habits: Habit[]; byHabit: ByHabit }>({ settings, habits, byHabit });
  useEffect(() => {
    live.current = { settings, habits, byHabit };
  }, [settings, habits, byHabit]);
  useEffect(() => {
    if (!loaded || pushOn !== false) return;
    const tick = async () => {
      const { settings: s, habits: hs, byHabit: bh } = live.current;
      if (!s.notifyEnabled || !notifSupported() || Notification.permission !== 'granted') return;
      const now = new Date();
      const tk = toKey(now);
      const minutes = now.getHours() * 60 + now.getMinutes();
      for (const x of dueHabits(hs, bh, tk, minutes, handledToday(tk))) {
        markHandled(tk, [x.id]);
        await showNotification(`⏰ ${x.name}`, 'Not ticked yet today. Keep your streak alive! 🔥', `habit-${x.id}`).catch(console.error);
      }
      if (s.lastNotified === tk || minutes < minutesOf(s.reminderTime)) return;
      const left = dailyLeft(hs, bh, tk, s.reminderTime);
      updateSettings({ lastNotified: tk });
      if (left > 0) {
        await showNotification('⏰ Habit reminder', `${left} habit${left === 1 ? '' : 's'} left today. Keep your streak alive! 🔥`).catch(
          console.error
        );
      }
    };
    void tick();
    const id = setInterval(() => void tick(), 60000);
    return () => clearInterval(id);
  }, [loaded, pushOn, updateSettings]);

  // ---------- actions ----------
  const toggle = (habitId: string, k: string) => {
    if (k > toKey(new Date())) return;
    const key = `${habitId}|${k}`;
    const done = !checks.has(key);
    setChecks((prev) => {
      const next = new Set(prev);
      if (done) next.add(key);
      else next.delete(key);
      return next;
    });
    repo.setCheck(habitId, k, done).catch(saveFailed);
  };

  /** For reminders without push: a time already past today starts tomorrow. */
  const planToday = (h: Habit) => {
    const now = new Date();
    const past = !!h.reminderTime && minutesOf(h.reminderTime) < now.getHours() * 60 + now.getMinutes();
    markHandled(toKey(now), [h.id], past);
  };
  const saveHabit = (h: Habit) => {
    if (h.reminderTime !== allHabits.find((x) => x.id === h.id)?.reminderTime) planToday(h);
    setAllHabits((hs) => hs.map((x) => (x.id === h.id ? h : x)));
    repo.updateHabit(h).catch(saveFailed);
  };
  const addHabit = (h: NewHabit) => {
    const habit: Habit = {
      ...h,
      id: `h${Date.now().toString(36)}`,
      order: allHabits.length ? Math.max(...allHabits.map((x) => x.order)) + 1 : 0,
      archivedAt: null,
    };
    planToday(habit);
    setAllHabits((hs) => [...hs, habit]);
    repo.createHabit(habit).catch(saveFailed);
    flash(`Added “${habit.name}”`);
  };
  const showError = (title: string, message: string) =>
    ask({ icon: 'warning', title, message, confirmLabel: 'OK', danger: true, notice: true });
  const deleteHabit = async (h: Habit) => {
    const ok = await ask({
      icon: 'trash',
      title: `Delete “${h.name}”?`,
      message: 'It disappears from your lists and badges, but its history is kept.',
      confirmLabel: 'Delete',
      danger: true,
    });
    if (!ok) return;
    const archivedAt = new Date().toISOString();
    setAllHabits((hs) => hs.map((x) => (x.id === h.id ? { ...x, archivedAt } : x)));
    repo.archiveHabit(h.id).catch(saveFailed);
  };
  const moveHabit = (id: string, dir: -1 | 1) => {
    const list = [...habits];
    const i = list.findIndex((x) => x.id === id);
    const j = i + dir;
    if (i < 0 || j < 0 || j >= list.length) return;
    [list[i], list[j]] = [list[j], list[i]];
    const order = new Map(list.map((x, n) => [x.id, n]));
    setAllHabits((hs) => hs.map((x) => (order.has(x.id) ? { ...x, order: order.get(x.id)! } : x)).sort(byOrder));
    repo.reorderHabits(list.map((x) => x.id)).catch(saveFailed);
  };

  const exportBackup = () => {
    const now = new Date().toISOString();
    downloadFile(
      `habit-tracker-backup-${todayKey}.json`,
      buildBackup({ habits: allHabits, checks, settings: { ...settings, lastBackup: now } }),
      'application/json'
    );
    updateSettings({ lastBackup: now });
    flash('Backup downloaded');
  };
  const importBackup = async (file: File) => {
    try {
      const data = parseBackup(await file.text());
      const ok = await ask({
        icon: 'folder',
        title: 'Restore this backup?',
        message: `It has ${data.habits.length} habits and ${data.checks.length} check-ins, and replaces all the data in your account.`,
        confirmLabel: 'Restore',
        danger: true,
      });
      if (!ok) return;
      const s: Settings = { ...DEFAULT_SETTINGS, ...data.settings, seeded: true, seenBadges: null };
      await repo.replaceAll({ habits: data.habits, checks: data.checks, settings: s });
      setLoadCount((n) => n + 1);
      flash('Backup restored');
    } catch (e) {
      if (isSignedOutError(e)) onSessionEnded();
      else void showError("Couldn't restore the backup", errorText(e) || 'Could not read that file.');
    }
  };
  const exportCsv = () => {
    const dim = daysInMonth(view.y, view.m);
    downloadFile(
      `habits-${view.y}-${String(view.m + 1).padStart(2, '0')}.csv`,
      buildMonthCsv(habits, byHabit, view.y, view.m, dim),
      'text/csv'
    );
  };
  const calendarReminder = () => {
    downloadFile('habit-reminder.ics', buildReminderIcs(settings.reminderTime), 'text/calendar');
    flash('Open the downloaded file to add the reminder to your calendar');
  };
  const enableNotifications = async () => {
    if (!notifSupported()) return;
    const p = await Notification.requestPermission();
    setNotifState(p);
    if (p === 'granted') {
      updateSettings({ notifyEnabled: true });
      flash('Notifications on');
    }
  };
  const disableNotifications = () => {
    updateSettings({ notifyEnabled: false });
    setPushOn(null);
    removePush().catch(console.error);
  };
  const passwordChanged = () => {
    flash('Password changed');
    // The server forgot every device's reminders with their sessions; this one is still signed in.
    if (pushOn) registerPush().then(setPushOn, console.error);
  };
  const testNotification = () => {
    const test = async () => {
      if (!pushOn) return showNotification('⏰ Habit reminder', 'This is how your daily reminder will look.');
      if ((await sendTestPush()) === 0) throw new Error('The notification service did not accept it. Turn notifications off and on again.');
      flash('Test sent to your devices');
    };
    test().catch((e: unknown) => void showError("Couldn't show a notification", errorText(e)));
  };
  const install = async () => {
    if (!installPrompt) return;
    await installPrompt.prompt();
    await installPrompt.userChoice;
    setInstallPrompt(null);
  };

  if (error) {
    return (
      <div className="center-msg">
        <p>{error}</p>
        <button
          className="btn"
          onClick={() => {
            setError(null);
            setLoadCount((n) => n + 1);
          }}
        >
          Try again
        </button>
      </div>
    );
  }
  if (!loaded) {
    return (
      <div className="center-msg">
        <p>Loading…</p>
      </div>
    );
  }

  const userName = user.displayName?.trim() || user.email;

  return (
    <div className={`app ${sidebarCollapsed ? 'side-collapsed' : 'side-expanded'}`}>
      <header
        className={`topbar ${sidebarCollapsed && peek ? 'peek' : ''}`}
        onPointerEnter={onSidebarEnter}
        onPointerLeave={onSidebarLeave}
      >
        <div className="brand-row">
          <div className="brand">
            <span className="brand-logo" aria-hidden="true">
              <Icon name="logo" />
            </span>
            <span>Habit Tracker</span>
          </div>
          <button
            type="button"
            className="side-toggle"
            onClick={toggleSidebar}
            aria-label={sidebarCollapsed ? 'Expand sidebar' : 'Collapse sidebar'}
            aria-expanded={!sidebarCollapsed}
            title={sidebarCollapsed ? 'Expand sidebar' : 'Collapse sidebar'}
          >
            <Icon name={sidebarCollapsed ? 'sidebar-expand' : 'sidebar-collapse'} />
          </button>
        </div>
        <nav className="tabs" aria-label="Main">
          {(user.roles.includes('Admin') ? [...TABS, ADMIN_TAB] : TABS).map((t) => (
            <button
              key={t.id}
              className={tab === t.id ? 'active' : ''}
              aria-current={tab === t.id ? 'page' : undefined}
              onClick={() => setTab(t.id)}
            >
              <span className="tab-icon" aria-hidden="true">
                <Icon name={t.icon} />
              </span>
              <span className="tab-label">{t.label}</span>
            </button>
          ))}
        </nav>
        <p className="tagline">
          Track your habits. Build discipline. <b>Transform your life.</b>
        </p>
        <button
          type="button"
          className="user-chip"
          onClick={() => setTab('settings')}
          aria-label={`Signed in as ${userName}. Open account settings`}
          title={`Signed in as ${user.email}`}
        >
          <span className="user-avatar" aria-hidden="true">
            {[...userName][0].toUpperCase()}
          </span>
          <span className="user-text">
            <span className="user-name">{userName}</span>
            {userName !== user.email && <span className="user-email">{user.email}</span>}
          </span>
        </button>
        <button
          type="button"
          className="theme-toggle"
          onClick={() => updateSettings({ theme: dark ? 'light' : 'dark' })}
          aria-label={dark ? 'Switch to light mode' : 'Switch to dark mode'}
          title={dark ? 'Switch to light mode' : 'Switch to dark mode'}
        >
          <Icon name={dark ? 'sun' : 'moon'} />
          <span className="theme-label">{dark ? 'Light mode' : 'Dark mode'}</span>
        </button>
        <div className="sign-out-row">
          <button
            type="button"
            className="theme-toggle sign-out"
            onClick={() => onSignOut(false)}
            aria-label={`Sign out (${user.email})`}
            title={`Sign out (${user.email})`}
          >
            <Icon name="logout" />
            <span className="theme-label">Sign out</span>
          </button>
          <span className="app-version">v{APP_VERSION}</span>
        </div>
      </header>

      <main>
        {settings.notifyEnabled && notifState === 'default' && !bannerClosed && (
          <div className="card notify-banner" role="region" aria-label="Notifications">
            <p>
              <Icon name="bell" className="inline-icon" /> <b>Get your habit reminders on this device.</b> Your browser will ask you to
              allow notifications.
            </p>
            <div className="btn-row">
              <button className="btn" onClick={() => void enableNotifications()}>
                Allow
              </button>
              <button
                className="btn ghost"
                onClick={() => {
                  localStorage.setItem(BANNER_CLOSED, '1');
                  setBannerClosed(true);
                }}
              >
                Not now
              </button>
            </div>
          </div>
        )}
        {tab === 'today' && (
          <TodayView
            habits={habits}
            byHabit={byHabit}
            toggle={toggle}
            todayKey={todayKey}
            perfectStreak={perfectStreak}
            goSettings={() => setTab('settings')}
          />
        )}
        {tab === 'month' && (
          <MonthView habits={habits} byHabit={byHabit} toggle={toggle} todayKey={todayKey} view={view} setView={setView} wide={wide} />
        )}
        {tab === 'stats' && (
          <StatsView habits={habits} byHabit={byHabit} todayKey={todayKey} view={view} setView={setView} perfectStreak={perfectStreak} />
        )}
        {tab === 'badges' && <BadgesView badges={badges} habits={habits} seen={seen} />}
        {tab === 'settings' && (
          <SettingsView
            user={user}
            onSignOut={onSignOut}
            onPasswordChanged={passwordChanged}
            onSessionEnded={onSessionEnded}
            habits={habits}
            onSaveHabit={saveHabit}
            onAddHabit={addHabit}
            onDeleteHabit={(h) => void deleteHabit(h)}
            onMoveHabit={moveHabit}
            settings={settings}
            updateSettings={updateSettings}
            onExport={exportBackup}
            onImport={(f) => void importBackup(f)}
            onExportCsv={exportCsv}
            view={view}
            onCalendarReminder={calendarReminder}
            onEnableNotifications={() => void enableNotifications()}
            onDisableNotifications={disableNotifications}
            onTestNotification={testNotification}
            pushOn={pushOn}
            notifState={notifState}
            installPrompt={installPrompt}
            onInstall={() => void install()}
            isStandalone={isStandalone}
          />
        )}
        {tab === 'admin' && user.roles.includes('Admin') && <AdminView me={user} onSessionEnded={onSessionEnded} />}
      </main>

      {dialog}
      {toast && (
        <div className="toast" role="status">
          {toast}
        </div>
      )}
      {fresh.length > 0 && <Celebration badge={fresh[0]} more={fresh.length - 1} onClose={closeCelebration} />}
    </div>
  );
}
