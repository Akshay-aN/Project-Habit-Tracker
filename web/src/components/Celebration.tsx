import type { Badge } from '../types.ts';
import Icon from './Icon.tsx';

const COLORS = ['#22c55e', '#3b78d8', '#f59e0b', '#ef4444', '#a855f7', '#ec4899'];

interface CelebrationProps {
  badge: Badge;
  more: number;
  onClose: () => void;
}

export default function Celebration({ badge, more, onClose }: CelebrationProps) {
  const bits = Array.from({ length: 48 }, (_, i) => ({
    left: (i * 37) % 100,
    delay: (i % 12) * 0.08,
    dur: 1.8 + ((i * 7) % 10) / 10,
    color: COLORS[i % COLORS.length],
    rot: (i * 47) % 360,
  }));
  return (
    <div className="overlay" role="dialog" aria-modal="true" aria-label="New badge earned" onClick={onClose}>
      <div className="confetti" aria-hidden="true">
        {bits.map((b, i) => (
          <i
            key={i}
            style={{
              left: `${b.left}%`,
              background: b.color,
              animationDelay: `${b.delay}s`,
              animationDuration: `${b.dur}s`,
              transform: `rotate(${b.rot}deg)`,
            }}
          />
        ))}
      </div>
      <div className="celebrate-card" onClick={(e) => e.stopPropagation()}>
        <small>New badge unlocked!</small>
        <div className="big-icon">
          <Icon name={badge.icon} />
        </div>
        <h2>{badge.name}</h2>
        <p className="muted">{badge.desc}</p>
        <button className="btn" onClick={onClose} autoFocus>
          {more ? `Next (${more} more)` : 'Awesome!'}
        </button>
      </div>
    </div>
  );
}
