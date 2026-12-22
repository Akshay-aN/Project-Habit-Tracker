import { useState } from 'react';
import Donut from './Donut.tsx';
import Icon, { HabitIcon } from './Icon.tsx';
import { friendlyDate, isScheduledOn, shiftKey } from '../lib/dates.ts';
import { streakInfo } from '../lib/stats.ts';
import type { ByHabit, Habit } from '../types.ts';

interface TodayViewProps {
  habits: Habit[];
  byHabit: ByHabit;
  toggle: (habitId: string, dateKey: string) => void;
  todayKey: string;
  perfectStreak: number;
  goSettings: () => void;
}

export default function TodayView({ habits: allHabits, byHabit, toggle, todayKey, perfectStreak, goSettings }: TodayViewProps) {
  const [day, setDay] = useState(todayKey);
  // When midnight passes, jump to the new today (React's pattern for resetting state when a prop changes).
  const [shownToday, setShownToday] = useState(todayKey);
  if (shownToday !== todayKey) {
    setShownToday(todayKey);
    setDay(todayKey);
  }

  // Only the habits scheduled on this weekday.
  const habits = allHabits.filter((h) => isScheduledOn(h.days, day));
  const done = habits.filter((h) => byHabit.get(h.id)?.has(day)).length;
  const left = habits.length - done;
  const all = habits.length > 0 && left === 0;

  return (
    <section className="page today-page">
      <div className="day-nav">
        <button className="icon-btn" onClick={() => setDay(shiftKey(day, -1))} aria-label="Previous day">
          <Icon name="prev" />
        </button>
        <div>
          <h2>{friendlyDate(day, todayKey)}</h2>
          {day !== todayKey && (
            <button className="link" onClick={() => setDay(todayKey)}>
              Back to today
            </button>
          )}
        </div>
        <button className="icon-btn" disabled={day >= todayKey} onClick={() => setDay(shiftKey(day, 1))} aria-label="Next day">
          <Icon name="next" />
        </button>
      </div>

      <div className="card today-hero">
        <Donut
          value={habits.length ? done / habits.length : 0}
          color="var(--accent)"
          track="var(--track)"
          size={116}
          stroke={14}
          label={`${done}/${habits.length}`}
          sub="done"
        />
        <div>
          <h3>
            {all ? (
              <>
                All done! <Icon name="star" className="inline-icon" />
              </>
            ) : done === 0 ? (
              <>
                Let's get started <Icon name="muscle" className="inline-icon" />
              </>
            ) : (
              'Keep going!'
            )}
          </h3>
          <p className="muted">
            {all
              ? 'Every habit for this day is done. Amazing discipline.'
              : `${left} habit${left === 1 ? '' : 's'} left${day === todayKey ? ' today' : ''}.`}
          </p>
          <p className="streak-pill">
            <Icon name="fire" className="inline-icon" /> Perfect-day streak: <b>{perfectStreak}</b> day{perfectStreak === 1 ? '' : 's'}
          </p>
        </div>
      </div>

      {!allHabits.length ? (
        <p className="empty">
          No habits yet.{' '}
          <button className="link" onClick={goSettings}>
            Add your first habit
          </button>
        </p>
      ) : (
        !habits.length && <p className="empty">Nothing is scheduled for this day. Enjoy the rest!</p>
      )}

      <ul className="habit-list">
        {habits.map((h) => {
          const on = !!byHabit.get(h.id)?.has(day);
          const { current, best } = streakInfo(byHabit.get(h.id), todayKey);
          return (
            <li key={h.id}>
              <button className={`habit-card ${on ? 'on' : ''}`} aria-pressed={on} onClick={() => toggle(h.id, day)}>
                <HabitIcon value={h.emoji} className="habit-emoji" />
                <span className="habit-info">
                  <b>{h.name}</b>
                  <small>
                    {current > 0 ? (
                      <>
                        <Icon name="fire" className="inline-icon" /> {current} day streak
                      </>
                    ) : (
                      'No streak yet'
                    )}{' '}
                    · Best {best}
                  </small>
                </span>
                <span className="tick" aria-hidden="true">
                  {on && <Icon name="tick" />}
                </span>
              </button>
            </li>
          );
        })}
      </ul>
    </section>
  );
}
