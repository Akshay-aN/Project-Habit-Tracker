import { MONTHS } from '../lib/dates.ts';
import type { YearMonth } from '../types.ts';
import Icon from './Icon.tsx';

interface MonthNavProps {
  view: YearMonth;
  setView: (v: YearMonth) => void;
  suffix?: string;
}

export default function MonthNav({ view, setView, suffix = '' }: MonthNavProps) {
  const go = (delta: number) => {
    const d = new Date(view.y, view.m + delta, 1);
    setView({ y: d.getFullYear(), m: d.getMonth() });
  };
  return (
    <div className="month-nav">
      <button className="icon-btn" onClick={() => go(-1)} aria-label="Previous month">
        <Icon name="prev" />
      </button>
      <h2>
        ({MONTHS[view.m]}) {view.y}
        {suffix}
      </h2>
      <button className="icon-btn" onClick={() => go(1)} aria-label="Next month">
        <Icon name="next" />
      </button>
    </div>
  );
}
