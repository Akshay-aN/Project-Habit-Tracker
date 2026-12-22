import type { Badge, Habit } from '../types.ts';
import Icon, { HabitIcon } from './Icon.tsx';

interface BadgesViewProps {
  badges: Badge[];
  habits: Habit[];
  seen: Set<string>;
}

function BadgeTile({ b, earned }: { b: Badge; earned: boolean }) {
  return (
    <div className={`badge ${earned ? 'earned' : 'locked'}`} title={b.desc}>
      <span className="badge-icon">
        <Icon name={earned ? b.icon : 'lock'} />
      </span>
      <b>{b.name}</b>
      <small>{b.desc}</small>
      {!earned && (
        <div className="bar thin">
          <i style={{ width: `${b.progress * 100}%` }} />
        </div>
      )}
    </div>
  );
}

export default function BadgesView({ badges, habits, seen }: BadgesViewProps) {
  const isEarned = (b: Badge) => b.earned || seen.has(b.id);
  const global = badges.filter((b) => b.group === 'global');
  const earnedCount = badges.filter(isEarned).length;

  return (
    <section className="page">
      <div className="page-head">
        <h2>Badges</h2>
        <span className="pill">
          {earnedCount} / {badges.length} earned
        </span>
      </div>

      <div className="card">
        <h3>Achievements</h3>
        <div className="badge-grid">
          {global.map((b) => (
            <BadgeTile key={b.id} b={b} earned={isEarned(b)} />
          ))}
        </div>
      </div>

      <div className="card">
        <h3>Streak badges</h3>
        {!habits.length && <p className="muted">Add habits to unlock streak badges.</p>}
        {habits.map((h) => (
          <div key={h.id} className="habit-badges">
            <h4>
              <HabitIcon value={h.emoji} className="inline-icon" /> {h.name}
            </h4>
            <div className="badge-row">
              {badges
                .filter((b) => b.group === h.id)
                .map((b) => (
                  <BadgeTile key={b.id} b={b} earned={isEarned(b)} />
                ))}
            </div>
          </div>
        ))}
      </div>
    </section>
  );
}
