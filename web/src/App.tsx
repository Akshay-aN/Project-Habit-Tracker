import { useCallback, useEffect, useMemo, useRef, useState, type PointerEvent as ReactPointerEvent } from 'react';
import { repo, requestPersistentStorage, buildBackup, parseBackup } from './storage/repository.ts';
import { toKey, daysInMonth } from './lib/dates.ts';
import { buildByHabit, computeBadges, perfectDays, streakInfo } from './lib/stats.ts';
import { downloadFile, buildReminderIcs, buildMonthCsv } from './lib/files.ts';
import TodayView from './components/TodayView.tsx';
import MonthView from './components/MonthView.tsx';
import StatsView from './components/StatsView.tsx';
import BadgesView from './components/BadgesView.tsx';
import SettingsView, { type BeforeInstallPromptEvent, type NewHabit } from './components/SettingsView.tsx';
import Celebration from './components/Celebration.tsx';
import Icon, { type IconName } from './components/Icon.tsx';
import type { Badge, ByHabit, CheckKey, Habit, NotifState, Settings, YearMonth } from './types.ts';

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
).map(([emoji, name], i) => ({ id: `h${i + 1}`, emoji, name, goal: 31, order: i }));

const DEFAULT_SETTINGS: Settings = {
  seeded: false,
  theme: 'system',
  reminderTime: '20:00',
  notifyEnabled: false,
  lastNotified: null,
  lastBackup: null,
  seenBadges: null,
  sidebarCollapsed: null,
};

type TabId = 'today' | 'month' | 'stats' | 'badges' | 'settings';
const TABS: { id: TabId; icon: IconName; label: string }[] = [
  { id: 'today', icon: 'today', label: 'Today' },
  { id: 'month', icon: 'month', label: 'Month' },
  { id: 'stats', icon: 'stats', label: 'Stats' },
  { id: 'badges', icon: 'badges', label: 'Badges' },
  { id: 'settings', icon: 'settings', label: 'Settings' },
];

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

async function showNotification(title: string, body: string): Promise<void> {
  const reg = await navigator.serviceWorker?.getRegistration();
  const opts: NotificationOptions = { body, icon: './icon-192.png', badge: './icon-192.png', tag: 'habit-reminder' };
  if (reg) await reg.showNotification(title, opts);
  else new Notification(title, opts);
}

const errorMessage = (e: unknown): string => (e instanceof Error ? e.message : 'Something went wrong.');

export default function App() {
  const [loaded, setLoaded] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [habits, setHabits] = useState<Habit[]>([]);
  const [checks, setChecks] = useState<Set<CheckKey>>(() => new Set());
  const [settings, setSettings] = useState<Settings>(DEFAULT_SETTINGS);
  const [tab, setTab] = useState<TabId>('today');
  const [celebrate, setCelebrate] = useState<Badge[]>([]);
  const [toast, setToast] = useState<string | null>(null);
  const [installPrompt, setInstallPrompt] = useState<BeforeInstallPromptEvent | null>(null);
  const [notifState, setNotifState] = useState<NotifState>(() => (notifSupported() ? Notification.permission : 'unsupported'));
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

  // ---------- load ----------
  useEffect(() => {
    let cancelled = false;
    (async () => {
      try {
        void requestPersistentStorage();
        const data = await repo.loadAll();
        let s: Settings = { ...DEFAULT_SETTINGS, ...(data.settings ?? {}) };
        let hs = data.habits;
        if (!s.seeded && hs.length === 0) {
          hs = DEFAULT_HABITS;
          await repo.saveHabits(hs);
          s = { ...s, seeded: true };
          await repo.saveSettings(s);
        }
        if (cancelled) return;
        setHabits([...hs].sort((a, b) => a.order - b.order));
        setChecks(new Set(data.checks));
        setSettings(s);
        setLoaded(true);
      } catch (e) {
        console.error(e);
        setError('Could not open on-device storage. If you are in private browsing mode, switch to a normal window.');
      }
    })();
    return () => {
      cancelled = true;
    };
  }, []);

  useEffect(() => {
    if (loaded) repo.saveSettings(settings).catch(console.error);
  }, [settings, loaded]);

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
  const byHabit = useMemo(() => buildByHabit(checks), [checks]);
  const perfect = useMemo(() => perfectDays(habits, byHabit), [habits, byHabit]);
  const perfectStreak = useMemo(() => streakInfo(perfect, todayKey).current, [perfect, todayKey]);
  const badges = useMemo(
    () => computeBadges(habits, byHabit, checks.size, perfect, todayKey),
    [habits, byHabit, checks, perfect, todayKey]
  );
  const seen = useMemo(() => new Set(settings.seenBadges ?? []), [settings.seenBadges]);

  // New badges -> celebration (silent on first run so old progress doesn't flood the screen)
  useEffect(() => {
    if (!loaded) return;
    const fresh = badges.filter((b) => b.earned && !seen.has(b.id));
    if (!fresh.length && settings.seenBadges) return;
    if (settings.seenBadges) setCelebrate((q) => [...q, ...fresh.filter((b) => !q.some((x) => x.id === b.id))]);
    updateSettings({ seenBadges: [...seen, ...fresh.map((b) => b.id)] });
  }, [badges, loaded]); // eslint-disable-line react-hooks/exhaustive-deps

  // ---------- reminders while the app is open / in the background ----------
  const live = useRef<{ settings: Settings; habits: Habit[]; byHabit: ByHabit }>({ settings, habits, byHabit });
  live.current = { settings, habits, byHabit };
  useEffect(() => {
    if (!loaded) return;
    const tick = async () => {
      const { settings: s, habits: hs, byHabit: bh } = live.current;
      if (!s.notifyEnabled || !notifSupported() || Notification.permission !== 'granted') return;
      const now = new Date();
      const tk = toKey(now);
      if (s.lastNotified === tk) return;
      const [h, mi] = s.reminderTime.split(':').map(Number);
      if (now.getHours() * 60 + now.getMinutes() < h * 60 + mi) return;
      const left = hs.filter((x) => !bh.get(x.id)?.has(tk)).length;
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
  }, [loaded, updateSettings]);

  const flash = (msg: string) => {
    setToast(msg);
    setTimeout(() => setToast(null), 2600);
  };

  // ---------- actions ----------
  const toggle = useCallback((habitId: string, k: string) => {
    if (k > toKey(new Date())) return;
    const key = `${habitId}|${k}`;
    setChecks((prev) => {
      const next = new Set(prev);
      const done = !next.has(key);
      if (done) next.add(key);
      else next.delete(key);
      repo.setCheck(habitId, k, done).catch(console.error);
      return next;
    });
  }, []);

  const saveHabit = (h: Habit) => {
    setHabits((hs) => hs.map((x) => (x.id === h.id ? h : x)));
    repo.saveHabits([h]).catch(console.error);
  };
  const addHabit = (h: NewHabit) => {
    const habit: Habit = {
      ...h,
      id: `h${Date.now().toString(36)}`,
      order: habits.length ? Math.max(...habits.map((x) => x.order)) + 1 : 0,
    };
    setHabits((hs) => [...hs, habit]);
    repo.saveHabits([habit]).catch(console.error);
    flash(`Added “${habit.name}”`);
  };
  const deleteHabit = (h: Habit) => {
    if (!window.confirm(`Delete “${h.name}” and all of its history? This can't be undone.`)) return;
    setHabits((hs) => hs.filter((x) => x.id !== h.id));
    setChecks((prev) => new Set([...prev].filter((k) => !k.startsWith(`${h.id}|`))));
    repo.deleteHabit(h.id).catch(console.error);
  };
  const moveHabit = (id: string, dir: -1 | 1) => {
    const list = [...habits];
    const i = list.findIndex((x) => x.id === id);
    const j = i + dir;
    if (i < 0 || j < 0 || j >= list.length) return;
    [list[i], list[j]] = [list[j], list[i]];
    const re = list.map((x, n) => ({ ...x, order: n }));
    setHabits(re);
    repo.saveHabits(re).catch(console.error);
  };

  const exportBackup = () => {
    const now = new Date().toISOString();
    downloadFile(
      `habit-tracker-backup-${todayKey}.json`,
      buildBackup({ habits, checks, settings: { ...settings, lastBackup: now } }),
      'application/json'
    );
    updateSettings({ lastBackup: now });
    flash('Backup downloaded');
  };
  const importBackup = async (file: File) => {
    try {
      const data = parseBackup(await file.text());
      if (
        !window.confirm(`Restore ${data.habits.length} habits and ${data.checks.length} check-ins? This replaces the data on this device.`)
      )
        return;
      const s: Settings = { ...DEFAULT_SETTINGS, ...data.settings, seeded: true };
      await repo.replaceAll({ habits: data.habits, checks: data.checks, settings: s });
      setHabits([...data.habits].sort((a, b) => (a.order ?? 0) - (b.order ?? 0)));
      setChecks(new Set(data.checks));
      setSettings(s);
      flash('Backup restored');
    } catch (e) {
      window.alert(errorMessage(e) || 'Could not read that file.');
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
  const testNotification = () => {
    showNotification('⏰ Habit reminder', 'This is how your daily reminder will look.').catch((e: unknown) =>
      window.alert(errorMessage(e))
    );
  };
  const install = async () => {
    if (!installPrompt) return;
    await installPrompt.prompt();
    await installPrompt.userChoice;
    setInstallPrompt(null);
  };

  const backupDue = checks.size > 20 && (!settings.lastBackup || Date.now() - new Date(settings.lastBackup).getTime() > 7 * 864e5);

  if (error)
    return (
      <div className="center-msg">
        <p>{error}</p>
      </div>
    );
  if (!loaded)
    return (
      <div className="center-msg">
        <p>Loading…</p>
      </div>
    );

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
          {TABS.map((t) => (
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
          className="theme-toggle"
          onClick={() => updateSettings({ theme: dark ? 'light' : 'dark' })}
          aria-label={dark ? 'Switch to light mode' : 'Switch to dark mode'}
          title={dark ? 'Switch to light mode' : 'Switch to dark mode'}
        >
          <Icon name={dark ? 'sun' : 'moon'} />
          <span className="theme-label">{dark ? 'Light mode' : 'Dark mode'}</span>
        </button>
      </header>

      <main>
        {tab === 'today' && (
          <TodayView
            habits={habits}
            byHabit={byHabit}
            toggle={toggle}
            todayKey={todayKey}
            perfectStreak={perfectStreak}
            backupDue={backupDue}
            onBackup={exportBackup}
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
            habits={habits}
            onSaveHabit={saveHabit}
            onAddHabit={addHabit}
            onDeleteHabit={deleteHabit}
            onMoveHabit={moveHabit}
            settings={settings}
            updateSettings={updateSettings}
            onExport={exportBackup}
            onImport={(f) => void importBackup(f)}
            onExportCsv={exportCsv}
            view={view}
            onCalendarReminder={calendarReminder}
            onEnableNotifications={() => void enableNotifications()}
            onTestNotification={testNotification}
            notifState={notifState}
            installPrompt={installPrompt}
            onInstall={() => void install()}
            isStandalone={isStandalone}
          />
        )}
      </main>

      {toast && (
        <div className="toast" role="status">
          {toast}
        </div>
      )}
      {celebrate.length > 0 && (
        <Celebration badge={celebrate[0]} more={celebrate.length - 1} onClose={() => setCelebrate((q) => q.slice(1))} />
      )}
    </div>
  );
}
