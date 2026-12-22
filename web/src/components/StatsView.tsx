import { useEffect, useState } from 'react';
import Donut from './Donut.tsx';
import BarTrend, { type BarPoint } from './BarTrend.tsx';
import MonthNav from './MonthNav.tsx';
import Icon, { HabitIcon } from './Icon.tsx';
import TrendChart, { type TrendPoint } from './TrendChart.tsx';
import { MONTHS, WEEK_COLORS, dateKey } from '../lib/dates.ts';
import { errorText, fetchStats } from '../lib/api.ts';
import { monthStats, streakInfo } from '../lib/stats.ts';
import type { ByHabit, Habit, StatsReport, Tally, YearMonth } from '../types.ts';

const pct = (v: number) => `${(v * 100).toFixed(2)}%`;
const short = (m: number) => MONTHS[m].slice(0, 3);

function weekPoint(start: string, tally: Tally, current: boolean): BarPoint {
  const [y, m, d] = start.split('-').map(Number);
  return { label: `${d} ${short(m - 1)}`, title: `Week of ${d} ${short(m - 1)} ${y}`, tally, current };
}
function monthPoint(period: string, tally: Tally, current: boolean): BarPoint {
  const [y, m] = period.split('-').map(Number);
  return { label: short(m - 1), title: `${MONTHS[m - 1]} ${y}`, tally, current };
}

/** Server-side completion and trends. Loaded each time the Stats tab opens, after pending saves finish. */
function useStatsReport(): { report: StatsReport | null; error: string | null } {
  const [state, setState] = useState<{ report: StatsReport | null; error: string | null }>({ report: null, error: null });
  useEffect(() => {
    let cancelled = false;
    fetchStats()
      .then((report) => !cancelled && setState({ report, error: null }))
      .catch((e: unknown) => !cancelled && setState({ report: null, error: errorText(e) }));
    return () => {
      cancelled = true;
    };
  }, []);
  return state;
}

interface StatsViewProps {
  habits: Habit[];
  byHabit: ByHabit;
  todayKey: string;
  view: YearMonth;
  setView: (v: YearMonth) => void;
  perfectStreak: number;
}

export default function StatsView({ habits, byHabit, todayKey, view, setView, perfectStreak }: StatsViewProps) {
  const { y, m } = view;
  const s = monthStats(habits, byHabit, y, m);
  const { report, error } = useStatsReport();
  const serverHabit = new Map(report?.habits.map((h) => [h.id, h]));

  // Plot up to today in the current month, the whole month in the past, nothing in the future.
  const lastDay = (() => {
    if (dateKey(y, m, 1) > todayKey) return 0;
    const [ty, tm, td] = todayKey.split('-').map(Number);
    return ty === y && tm - 1 === m ? td : s.dim;
  })();
  // Each day: habits done out of habits scheduled that day. Days with nothing scheduled are skipped.
  const points: TrendPoint[] = Array.from({ length: lastDay }, (_, i) => i + 1)
    .filter((d) => s.scheduledPerDay[d] > 0)
    .map((d) => ({ day: d, value: s.perDay[d] / s.scheduledPerDay[d] }));

  const ranked = [...s.perHabit].sort((a, b) => b.pct - a.pct || b.done - a.done);
  const top = ranked[0];
  const focus = ranked.at(-1);

  return (
    <section className="page">
      <MonthNav view={view} setView={setView} suffix=" Overview" />

      <div className="stat-cards">
        <div className="stat-card c1">
          <span>Total Habits</span>
          <b>{habits.length}</b>
        </div>
        <div className="stat-card c2">
          <span>Habits Completed</span>
          <b>{s.done}</b>
        </div>
        <div className="stat-card c3">
          <span>Completion %</span>
          <b>{pct(s.pct)}</b>
        </div>
        <div className="stat-card c4">
          <span>Perfect-day Streak</span>
          <b>
            <Icon name="fire-light" className="inline-icon" /> {perfectStreak}
          </b>
        </div>
      </div>

      <div className="card">
        <h3>Habit progress</h3>
        <TrendChart points={points} dim={s.dim} />
      </div>

      <div className="two-col">
        <div className="card">
          <h3>Weekly trend</h3>
          <p className="muted small">Last 12 weeks, Monday to Sunday. Scheduled days done, up to today.</p>
          {report ? (
            <BarTrend
              label="Completion per week"
              points={report.weeks.map((w, i) => weekPoint(w.period, w.tally, i === report.weeks.length - 1))}
            />
          ) : (
            <p className="muted">{error ? `Couldn't load trends: ${error}` : 'Loading…'}</p>
          )}
        </div>
        <div className="card">
          <h3>Monthly trend</h3>
          <p className="muted small">
            Last 12 months.
            {report?.allTime.completion != null && (
              <>
                {' '}
                All time: <b>{Math.round(report.allTime.completion * 100)}%</b> ({report.allTime.done} of {report.allTime.scheduled})
              </>
            )}
          </p>
          {report ? (
            <BarTrend
              label="Completion per month"
              points={report.months.map((mo, i) => monthPoint(mo.period, mo.tally, i === report.months.length - 1))}
            />
          ) : (
            <p className="muted">{error ? `Couldn't load trends: ${error}` : 'Loading…'}</p>
          )}
        </div>
      </div>

      <div className="two-col">
        <div className="card">
          <h3>Progress per week</h3>
          <div className="week-donuts">
            {s.perWeek.map((w, i) => (
              <div key={i} className="week-donut">
                <Donut
                  value={w.pct}
                  color={WEEK_COLORS[i].strong}
                  track={WEEK_COLORS[i].soft}
                  size={78}
                  stroke={13}
                  label={`${Math.round(w.pct * 100)}%`}
                />
                <small>Week {i + 1}</small>
              </div>
            ))}
          </div>
        </div>
        <div className="card">
          <h3>Habit summary</h3>
          {top && focus && habits.length > 1 ? (
            <div className="highlight-row">
              <div className="highlight good">
                <small>
                  <Icon name="trophy" className="inline-icon" /> Top performing habit
                </small>
                <b>
                  <HabitIcon value={top.habit.emoji} className="inline-icon" /> {top.habit.name}
                </b>
                <span>{pct(top.pct)} of goal</span>
              </div>
              <div className="highlight bad">
                <small>
                  <Icon name="target" className="inline-icon" /> Needs more focus
                </small>
                <b>
                  <HabitIcon value={focus.habit.emoji} className="inline-icon" /> {focus.habit.name}
                </b>
                <span>{pct(focus.pct)} of goal</span>
              </div>
            </div>
          ) : (
            <p className="muted">Add at least two habits to compare them.</p>
          )}
        </div>
      </div>

      <div className="card">
        <h3>All habits</h3>
        <div className="table-scroll">
          <table className="stats-table">
            <thead>
              <tr>
                <th>Habit</th>
                <th>Done</th>
                <th>Goal</th>
                <th>% of goal</th>
                <th>Streak</th>
                <th>Best</th>
                <th title="Scheduled days done since the habit started, up to today">All time</th>
              </tr>
            </thead>
            <tbody>
              {s.perHabit.map(({ habit, done, goal, pct: p }) => {
                const st = streakInfo(byHabit.get(habit.id), todayKey);
                return (
                  <tr key={habit.id}>
                    <td>
                      <HabitIcon value={habit.emoji} className="inline-icon" /> {habit.name}
                    </td>
                    <td>{done}</td>
                    <td>{goal}</td>
                    <td>
                      <div className="bar inline">
                        <i style={{ width: `${p * 100}%` }} />
                      </div>{' '}
                      {Math.round(p * 100)}%
                    </td>
                    <td>
                      {st.current ? (
                        <>
                          <Icon name="fire" className="inline-icon" /> {st.current}
                        </>
                      ) : (
                        '–'
                      )}
                    </td>
                    <td>{st.best}</td>
                    <td title={allTimeTitle(serverHabit.get(habit.id))}>{allTimeText(serverHabit.get(habit.id))}</td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      </div>
    </section>
  );
}

type HabitReport = StatsReport['habits'][number];

function allTimeText(h: HabitReport | undefined): string {
  if (!h) return '…';
  return h.allTime.completion === null ? '–' : `${Math.round(h.allTime.completion * 100)}%`;
}

function allTimeTitle(h: HabitReport | undefined): string | undefined {
  if (!h) return undefined;
  const [y, m, d] = h.start.split('-').map(Number);
  return `${h.allTime.done} of ${h.allTime.scheduled} scheduled days since ${d} ${short(m - 1)} ${y}`;
}
