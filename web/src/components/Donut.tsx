interface DonutProps {
  value: number;
  color: string;
  track: string;
  size?: number;
  stroke?: number;
  label?: string;
  sub?: string;
}

export default function Donut({ value, color, track, size = 96, stroke = 16, label, sub }: DonutProps) {
  const r = (size - stroke) / 2;
  const c = 2 * Math.PI * r;
  const v = Math.max(0, Math.min(1, value || 0));
  const mid = size / 2;
  return (
    <div className="donut" style={{ width: size, height: size }}>
      <svg viewBox={`0 0 ${size} ${size}`} width={size} height={size} aria-hidden="true">
        <circle cx={mid} cy={mid} r={r} fill="none" stroke={track} strokeWidth={stroke} />
        <circle
          cx={mid}
          cy={mid}
          r={r}
          fill="none"
          stroke={color}
          strokeWidth={stroke}
          strokeDasharray={`${c * v} ${c}`}
          transform={`rotate(-90 ${mid} ${mid})`}
          style={{ transition: 'stroke-dasharray .45s ease' }}
        />
      </svg>
      {label != null && (
        <div className="donut-label">
          <b>{label}</b>
          {sub && <span>{sub}</span>}
        </div>
      )}
    </div>
  );
}
