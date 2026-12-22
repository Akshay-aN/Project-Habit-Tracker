import Donut from './Donut.tsx';
import MonthNav from './MonthNav.tsx';
import Icon, { HabitIcon } from './Icon.tsx';
import TrendChart, { type TrendPoint } from './TrendChart.tsx';
import { WEEK_COLORS, dateKey } from '../lib/dates.ts';
import { monthStats, streakInfo } from '../lib/stats.ts';
import type { ByHabit, Habit, YearMonth } from '../types.ts';

const pct = (v: number) => `${(v * 100).toFixed(2)}%`;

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

  // Plot up to today in the current month, the whole month in the past, nothing in the future.
  const lastDay = (() => {
    if (dateKey(y, m, 1) > todayKey) return 0;
    const [ty, tm, td] = todayKey.split('-').map(Number);
    return ty === y && tm - 1 === m ? td : s.dim;
  })();
  const points: TrendPoint[] = habits.length
    ? Array.from({ length: lastDay }, (_, i) => ({ day: i + 1, value: s.perDay[i + 1] / habits.length }))
    : [];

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
