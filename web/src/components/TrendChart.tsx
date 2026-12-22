export interface TrendPoint {
  day: number;
  value: number;
}

// Daily completion % across the month, as a line with a soft area underneath.
export default function TrendChart({ points, dim }: { points: TrendPoint[]; dim: number }) {
  const W = 600,
    H = 200,
    L = 34,
    R = 10,
    T = 12,
    B = 26;
  const x = (d: number) => L + ((d - 1) / Math.max(dim - 1, 1)) * (W - L - R);
  const y = (v: number) => T + (1 - v) * (H - T - B);
  const line = points.map((p, i) => `${i ? 'L' : 'M'}${x(p.day).toFixed(1)},${y(p.value).toFixed(1)}`).join(' ');
  const last = points.at(-1);
  const area = last ? `${line} L${x(last.day)},${y(0)} L${x(points[0].day)},${y(0)} Z` : '';
  const ticks = [1, 8, 15, 22, 29].filter((d) => d <= dim);
  return (
    <svg className="trend" viewBox={`0 0 ${W} ${H}`} role="img" aria-label="Daily completion trend">
      <defs>
        <linearGradient id="trendFill" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="var(--accent)" stopOpacity=".35" />
          <stop offset="1" stopColor="var(--accent)" stopOpacity="0" />
        </linearGradient>
      </defs>
      {[0, 0.25, 0.5, 0.75, 1].map((v) => (
        <g key={v}>
          <line x1={L} x2={W - R} y1={y(v)} y2={y(v)} className="trend-grid" />
          <text x={L - 6} y={y(v) + 4} textAnchor="end" className="trend-axis">
            {v * 100}%
          </text>
        </g>
      ))}
      {ticks.map((d) => (
        <text key={d} x={x(d)} y={H - 6} textAnchor="middle" className="trend-axis">
          {d}
        </text>
      ))}
      {points.length > 0 && (
        <>
          <path d={area} fill="url(#trendFill)" />
          <path d={line} fill="none" stroke="var(--accent)" strokeWidth="2.5" strokeLinejoin="round" />
          {points.map((p) => (
            <circle key={p.day} cx={x(p.day)} cy={y(p.value)} r="3" fill="var(--card)" stroke="var(--accent)" strokeWidth="2">
              <title>{`Day ${p.day}: ${Math.round(p.value * 100)}%`}</title>
            </circle>
          ))}
        </>
      )}
      {!points.length && (
        <text x={W / 2} y={H / 2} textAnchor="middle" className="trend-axis">
          No data for this month yet
        </text>
      )}
    </svg>
  );
}
