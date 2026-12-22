import type { Tally } from '../types.ts';

export interface BarPoint {
  /** Short label under the bar, e.g. "14 Dec" or "Dec". */
  label: string;
  /** Longer label for the tooltip, e.g. "Week of 14 Dec 2026". */
  title: string;
  tally: Tally;
  /** The period still in progress (drawn lighter). */
  current?: boolean;
}

const pctText = (v: number) => `${Math.round(v * 100)}%`;

/** Completion % per week or month as bars. Periods with nothing scheduled show a dash. */
export default function BarTrend({ points, label }: { points: BarPoint[]; label: string }) {
  const W = 600,
    H = 210,
    L = 34,
    R = 8,
    T = 18,
    B = 26;
  const slot = (W - L - R) / Math.max(points.length, 1);
  const barW = Math.min(slot * 0.62, 34);
  const y = (v: number) => T + (1 - v) * (H - T - B);
  // With many bars, label every other one so the text doesn't collide.
  const every = points.length > 8 ? 2 : 1;

  return (
    <svg className="trend" viewBox={`0 0 ${W} ${H}`} role="img" aria-label={label}>
      {[0, 0.25, 0.5, 0.75, 1].map((v) => (
        <g key={v}>
          <line x1={L} x2={W - R} y1={y(v)} y2={y(v)} className="trend-grid" />
          <text x={L - 6} y={y(v) + 4} textAnchor="end" className="trend-axis">
            {v * 100}%
          </text>
        </g>
      ))}
      {points.map((p, i) => {
        const cx = L + slot * (i + 0.5);
        const v = p.tally.completion;
        const tip =
          v === null ? `${p.title}: nothing scheduled` : `${p.title}: ${pctText(v)} (${p.tally.done} of ${p.tally.scheduled} scheduled)`;
        return (
          <g key={p.title}>
            <title>{tip}</title>
            {/* full-height hit area so the tooltip works on short bars too */}
            <rect x={cx - slot / 2} y={T} width={slot} height={H - T - B} fill="transparent" />
            {v === null ? (
              <text x={cx} y={y(0) - 4} textAnchor="middle" className="trend-axis">
                –
              </text>
            ) : (
              <>
                <rect
                  x={cx - barW / 2}
                  y={y(v)}
                  width={barW}
                  height={Math.max(y(0) - y(v), 1)}
                  rx="4"
                  fill="var(--accent)"
                  opacity={p.current ? 0.55 : 1}
                />
                {points.length <= 12 && (
                  <text x={cx} y={y(v) - 5} textAnchor="middle" className="trend-axis bar-value">
                    {pctText(v)}
                  </text>
                )}
              </>
            )}
            {i % every === (points.length - 1) % every && (
              <text x={cx} y={H - 6} textAnchor="middle" className="trend-axis">
                {p.label}
              </text>
            )}
          </g>
        );
      })}
    </svg>
  );
}
