import { useEffect, useState } from 'react';
import Donut from './Donut.tsx';
import Icon, { HabitIcon } from './Icon.tsx';
import { friendlyDate, shiftKey } from '../lib/dates.ts';
import { streakInfo } from '../lib/stats.ts';
import type { ByHabit, Habit } from '../types.ts';

interface TodayViewProps {
  habits: Habit[];
  byHabit: ByHabit;
  toggle: (habitId: string, dateKey: string) => void;
  todayKey: string;
  perfectStreak: number;
  backupDue: boolean;
  onBackup: () => void;
  goSettings: () => void;
}

export default function TodayView({ habits, byHabit, toggle, todayKey, perfectStreak, backupDue, onBackup, goSettings }: TodayViewProps) {
  const [day, setDay] = useState(todayKey);
  useEffect(() => setDay(todayKey), [todayKey]);

  const done = habits.filter((h) => byHabit.get(h.id)?.has(day)).length;
  const left = habits.length - done;
  const all = habits.length > 0 && left === 0;

  return (
    <section className="page today-page">
      {backupDue && (
        <div className="banner">
          <span>
            <Icon name="save" className="inline-icon" /> It's been a while since your last backup. Your data lives only on this device.
          </span>
          <button className="btn small" onClick={onBackup}>
            Back up now
          </button>
        </div>
      )}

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
                Perfect day! <Icon name="star" className="inline-icon" />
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
              ? 'Every habit done. Amazing discipline.'
              : `${left} habit${left === 1 ? '' : 's'} left${day === todayKey ? ' today' : ''}.`}
          </p>
          <p className="streak-pill">
            <Icon name="fire" className="inline-icon" /> Perfect-day streak: <b>{perfectStreak}</b> day{perfectStreak === 1 ? '' : 's'}
          </p>
        </div>
      </div>

      {!habits.length && (
        <p className="empty">
          No habits yet.{' '}
          <button className="link" onClick={goSettings}>
            Add your first habit
          </button>
        </p>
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
