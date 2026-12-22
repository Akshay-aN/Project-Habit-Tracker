import { useState, type CSSProperties } from 'react';
import Donut from './Donut.tsx';
import MonthNav from './MonthNav.tsx';
import Icon, { HabitIcon } from './Icon.tsx';
import { DOW, WEEK_COLORS, dateKey, isScheduledOn } from '../lib/dates.ts';
import { monthStats, streakInfo, type MonthStats } from '../lib/stats.ts';
import type { ByHabit, Habit, WeekColor, YearMonth } from '../types.ts';

const pct = (v: number) => `${(v * 100).toFixed(2)}%`;
/** CSS custom property for the week colour, used by .cb and .week-tabs. */
const wk = (color: string) => ({ '--wk': color }) as CSSProperties;

interface MonthViewProps {
  habits: Habit[];
  byHabit: ByHabit;
  toggle: (habitId: string, dateKey: string) => void;
  todayKey: string;
  view: YearMonth;
  setView: (v: YearMonth) => void;
  wide: boolean;
}

export default function MonthView({ habits, byHabit, toggle, todayKey, view, setView, wide }: MonthViewProps) {
  const { y, m } = view;
  const s = monthStats(habits, byHabit, y, m);
  // On phones, open on the week that contains today. Reset when the month or today changes
  // (React's pattern for resetting state when props change).
  const todaysWeek = () => {
    const [ty, tm, td] = todayKey.split('-').map(Number);
    return ty === y && tm - 1 === m ? Math.floor((td - 1) / 7) : 0;
  };
  const [week, setWeek] = useState(todaysWeek);
  const shownFor = `${y}-${m}-${todayKey}`;
  const [weekFor, setWeekFor] = useState(shownFor);
  if (weekFor !== shownFor) {
    setWeekFor(shownFor);
    setWeek(todaysWeek());
  }

  if (!habits.length) {
    return (
      <section className="page">
        <MonthNav view={view} setView={setView} suffix=" Habit Tracker" />
        <p className="empty">No habits yet. Add some in Settings.</p>
      </section>
    );
  }

  const weekIdx = wide ? s.weeks.map((_, i) => i) : [Math.min(week, s.weeks.length - 1)];

  return (
    <section className="page">
      <MonthNav view={view} setView={setView} suffix=" Habit Tracker" />

      {!wide && (
        <div className="week-tabs" role="tablist">
          {s.weeks.map((days, i) => (
            <button
              key={i}
              role="tab"
              aria-selected={weekIdx[0] === i}
              className={weekIdx[0] === i ? 'active' : ''}
              style={wk(WEEK_COLORS[i].strong)}
              onClick={() => setWeek(i)}
            >
              Week {i + 1}
              <small>
                {days[0]}–{days.at(-1)}
              </small>
            </button>
          ))}
        </div>
      )}

      <div className="card grid-card">
        <div className="grid-scroll">
          <GridTable s={s} byHabit={byHabit} toggle={toggle} todayKey={todayKey} y={y} m={m} weekIdx={weekIdx} wide={wide} />
        </div>
      </div>

      {!wide && <MobileSummary s={s} weekIndex={weekIdx[0]} />}
    </section>
  );
}

interface GridTableProps {
  s: MonthStats;
  byHabit: ByHabit;
  toggle: (habitId: string, dateKey: string) => void;
  todayKey: string;
  y: number;
  m: number;
  weekIdx: number[];
  wide: boolean;
}
interface WeekCol {
  i: number;
  days: number[];
  c: WeekColor;
}

function GridTable({ s, byHabit, toggle, todayKey, y, m, weekIdx, wide }: GridTableProps) {
  const weeks: WeekCol[] = weekIdx.map((i) => ({ i, days: s.weeks[i], c: WEEK_COLORS[i] }));
  const cols = weeks.flatMap((w) => w.days.map((d) => ({ d, w })));
  const extra = wide ? 2 : 1;

  return (
    <table className={`grid ${wide ? 'wide' : 'compact'}`}>
      <thead>
        <tr>
          <th className="sticky habit-col head-label" rowSpan={2}>
            Habits
          </th>
          {weeks.map((w) => (
            <th key={w.i} colSpan={w.days.length} className="week-head" style={{ background: w.c.head }}>
              Week {w.i + 1}
            </th>
          ))}
          {wide ? (
            <>
              <th rowSpan={2} className="goal-col head-label">
                Goal
              </th>
              <th rowSpan={2} className="progress-col head-label">
                Progress
              </th>
            </>
          ) : (
            <th rowSpan={2} className="goal-col head-label">
              Done
            </th>
          )}
        </tr>
        <tr>
          {cols.map(({ d, w }) => {
            const k = dateKey(y, m, d);
            return (
              <th key={d} className={`date ${k === todayKey ? 'today' : ''}`} style={{ background: w.c.soft }}>
                <span className="dow">{DOW[new Date(y, m, d).getDay()]}</span>
                {d}
              </th>
            );
          })}
        </tr>
      </thead>
      <tbody>
        {s.perHabit.map(({ habit, done, goal, pct: p }) => {
          const set = byHabit.get(habit.id);
          const scheduledCols = cols.filter(({ d }) => isScheduledOn(habit.days, dateKey(y, m, d)));
          const weekDone = scheduledCols.filter(({ d }) => set?.has(dateKey(y, m, d))).length;
          const streak = streakInfo(set, todayKey);
          return (
            <tr key={habit.id}>
              <th
                className="sticky habit-col habit-name"
                scope="row"
                title={`${habit.name}: ${streak.current}-day streak, best ${streak.best}`}
              >
                <HabitIcon value={habit.emoji} className="emoji" />
                <span className="name">{habit.name}</span>
                {streak.current > 0 && (
                  <span className="grid-streak" aria-label={`${streak.current}-day streak`}>
                    <Icon name="fire" />
                    {streak.current}
                  </span>
                )}
              </th>
              {cols.map(({ d, w }) => {
                const k = dateKey(y, m, d);
                const on = !!set?.has(k);
                const future = k > todayKey;
                // Days the habit isn't scheduled on are greyed out but can still be ticked; they don't count toward the goal.
                const off = !isScheduledOn(habit.days, k);
                return (
                  <td key={d} style={{ background: w.c.soft }} className={k === todayKey ? 'today' : ''}>
                    <button
                      className={`cb ${on ? 'on' : ''} ${off ? 'off' : ''}`}
                      style={wk(w.c.strong)}
                      disabled={future}
                      aria-pressed={on}
                      aria-label={`${habit.name}, day ${d}${future ? ' (future)' : off ? ' (not scheduled)' : ''}`}
                      title={future ? 'Future day' : off ? "Not scheduled (doesn't count toward the goal)" : undefined}
                      onClick={() => toggle(habit.id, k)}
                    >
                      {on && <Icon name="tick" />}
                    </button>
                  </td>
                );
              })}
              {wide ? (
                <>
                  <td className="goal-col">{goal}</td>
                  <td className="progress-col">
                    <div className="bar" title={`${done} of ${goal}`}>
                      <i style={{ width: `${p * 100}%` }} />
                    </div>
                    <small>
                      {done}/{goal}
                    </small>
                  </td>
                </>
              ) : (
                <td className="goal-col">
                  {weekDone}/{scheduledCols.length}
                </td>
              )}
            </tr>
          );
        })}
      </tbody>
      <tfoot>
        <tr className="sum-row first">
          <th className="sticky habit-col">Habits Completed</th>
          {cols.map(({ d }) => (
            <td key={d}>{s.perDay[d]}</td>
          ))}
          {wide ? (
            <>
              <td className="goal-col">
                <b>{s.done}</b>
              </td>
              <td className="muted-cell">Total</td>
            </>
          ) : (
            <td />
          )}
        </tr>
        <tr className="sum-row">
          <th className="sticky habit-col">Habits Incomplete</th>
          {cols.map(({ d }) => (
            <td key={d}>{s.scheduledPerDay[d] - s.perDay[d]}</td>
          ))}
          {wide ? (
            <>
              <td className="goal-col">
                <b>{s.total - s.done}</b>
              </td>
              <td />
            </>
          ) : (
            <td />
          )}
        </tr>
        {wide && (
          <>
            <tr className="sum-row">
              <th className="sticky habit-col">Weekly Habits Completed</th>
              {weeks.map((w) => (
                <td key={w.i} colSpan={w.days.length}>
                  {s.perWeek[w.i].done}
                </td>
              ))}
              <td colSpan={extra} />
            </tr>
            <tr className="sum-row">
              <th className="sticky habit-col">Weekly Habits Incomplete</th>
              {weeks.map((w) => (
                <td key={w.i} colSpan={w.days.length}>
                  {s.perWeek[w.i].total - s.perWeek[w.i].done}
                </td>
              ))}
              <td colSpan={extra} className="muted-cell">
                Total Monthly Progress
              </td>
            </tr>
            <tr className="donut-row">
              <th className="sticky habit-col">Progress per Week</th>
              {weeks.map((w) => (
                <td key={w.i} colSpan={w.days.length}>
                  <Donut
                    value={s.perWeek[w.i].pct}
                    color={w.c.strong}
                    track={w.c.soft}
                    size={w.days.length < 5 ? 78 : 104}
                    stroke={w.days.length < 5 ? 14 : 20}
                  />
                </td>
              ))}
              <td colSpan={extra}>
                <Donut value={s.pct} color="#22c55e" track="#ef4444" size={120} stroke={24} label={pct(s.pct)} />
              </td>
            </tr>
            <tr className="sum-row pct-row">
              <th className="sticky habit-col">Percentage % per Week</th>
              {weeks.map((w) => (
                <td key={w.i} colSpan={w.days.length}>
                  <b>{pct(s.perWeek[w.i].pct)}</b>
                </td>
              ))}
              <td colSpan={extra}>
                <b>{pct(s.pct)}</b>
              </td>
            </tr>
          </>
        )}
      </tfoot>
    </table>
  );
}

function MobileSummary({ s, weekIndex }: { s: MonthStats; weekIndex: number }) {
  const w = s.perWeek[weekIndex];
  const c = WEEK_COLORS[weekIndex];
  return (
    <div className="summary-grid">
      <div className="card summary-card">
        <h3>Week {weekIndex + 1} progress</h3>
        <div className="summary-body">
          <Donut value={w.pct} color={c.strong} track={c.soft} size={104} stroke={18} label={pct(w.pct)} />
          <ul className="kv">
            <li>
              <span>Completed</span>
              <b>{w.done}</b>
            </li>
            <li>
              <span>Incomplete</span>
              <b>{w.total - w.done}</b>
            </li>
          </ul>
        </div>
      </div>
      <div className="card summary-card">
        <h3>Total monthly progress</h3>
        <div className="summary-body">
          <Donut value={s.pct} color="#22c55e" track="#ef4444" size={104} stroke={18} label={pct(s.pct)} />
          <ul className="kv">
            <li>
              <span>Completed</span>
              <b>{s.done}</b>
            </li>
            <li>
              <span>Incomplete</span>
              <b>{s.total - s.done}</b>
            </li>
          </ul>
        </div>
      </div>
      <div className="card summary-card full">
        <h3>Goal progress</h3>
        <ul className="goal-list">
          {s.perHabit.map(({ habit, done, goal, pct: p }) => (
            <li key={habit.id}>
              <span className="goal-name">
                <HabitIcon value={habit.emoji} className="inline-icon" /> {habit.name}
              </span>
              <div className="bar">
                <i style={{ width: `${p * 100}%` }} />
              </div>
              <small>
                {done}/{goal}
              </small>
            </li>
          ))}
        </ul>
      </div>
    </div>
  );
}
