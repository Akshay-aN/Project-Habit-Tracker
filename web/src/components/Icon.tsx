import type { CSSProperties } from 'react';
import type { IconType } from 'react-icons';
import {
  FaAppleWhole,
  FaArrowDown,
  FaArrowUp,
  FaBanSmoking,
  FaBed,
  FaBell,
  FaBicycle,
  FaBolt,
  FaBook,
  FaBookOpen,
  FaBrain,
  FaBriefcase,
  FaBroom,
  FaBullseye,
  FaCalendarCheck,
  FaChartColumn,
  FaChartLine,
  FaCheck,
  FaChevronLeft,
  FaChevronRight,
  FaCode,
  FaCrown,
  FaDesktop,
  FaDroplet,
  FaDumbbell,
  FaEllipsisVertical,
  FaFire,
  FaFloppyDisk,
  FaFolderOpen,
  FaGear,
  FaGraduationCap,
  FaGuitar,
  FaHandsPraying,
  FaHeart,
  FaLanguage,
  FaLeaf,
  FaLock,
  FaMedal,
  FaMobileScreenButton,
  FaMoon,
  FaMugHot,
  FaMusic,
  FaPaintbrush,
  FaPenNib,
  FaPersonRunning,
  FaPersonWalking,
  FaPiggyBank,
  FaPills,
  FaRegCalendarDays,
  FaRocket,
  FaSeedling,
  FaShoePrints,
  FaSquareCheck,
  FaStar,
  FaSun,
  FaRightFromBracket,
  FaTrashCan,
  FaTriangleExclamation,
  FaTrophy,
  FaUserShield,
  FaUsers,
} from 'react-icons/fa6';
import { MdBedtime, MdSelfImprovement } from 'react-icons/md';
import { TbDeviceMobileOff, TbLayoutSidebarLeftCollapse, TbLayoutSidebarLeftExpand, TbNumber100Small, TbSalad } from 'react-icons/tb';
import { GiBiceps } from 'react-icons/gi';
import { BsStars } from 'react-icons/bs';

/** `color: null` means the icon inherits the surrounding text colour (currentColor). */
interface IconDef {
  icon: IconType;
  color: string | null;
  label: string;
}

/** Every icon the app uses, with the colour of the emoji it replaced. */
export const ICONS = {
  // ---- habits ----
  workout: { icon: FaDumbbell, color: '#ef4444', label: 'Workout' },
  work: { icon: FaBriefcase, color: '#a16207', label: 'Work' },
  reading: { icon: FaBook, color: '#2563eb', label: 'Reading' },
  'no-phone': { icon: TbDeviceMobileOff, color: '#e11d48', label: 'Screen time' },
  diet: { icon: TbSalad, color: '#16a34a', label: 'Healthy diet' },
  water: { icon: FaDroplet, color: '#3b82f6', label: 'Water' },
  meditation: { icon: MdSelfImprovement, color: '#a855f7', label: 'Meditation' },
  learning: { icon: FaGraduationCap, color: '#4f46e5', label: 'Learning' },
  planning: { icon: FaRegCalendarDays, color: '#dc2626', label: 'Planning' },
  sleep: { icon: MdBedtime, color: '#6366f1', label: 'Sleep' },
  check: { icon: FaSquareCheck, color: '#16a34a', label: 'Check' },
  running: { icon: FaPersonRunning, color: '#f97316', label: 'Running' },
  walking: { icon: FaPersonWalking, color: '#0d9488', label: 'Walking' },
  cycling: { icon: FaBicycle, color: '#0891b2', label: 'Cycling' },
  health: { icon: FaHeart, color: '#ec4899', label: 'Health' },
  fruit: { icon: FaAppleWhole, color: '#dc2626', label: 'Fruit' },
  journal: { icon: FaPenNib, color: '#0f766e', label: 'Journaling' },
  'book-open': { icon: FaBookOpen, color: '#7c3aed', label: 'Study' },
  music: { icon: FaMusic, color: '#8b5cf6', label: 'Music' },
  guitar: { icon: FaGuitar, color: '#b45309', label: 'Instrument' },
  art: { icon: FaPaintbrush, color: '#c026d3', label: 'Art' },
  code: { icon: FaCode, color: '#0891b2', label: 'Coding' },
  language: { icon: FaLanguage, color: '#2563eb', label: 'Language' },
  brain: { icon: FaBrain, color: '#db2777', label: 'Mind' },
  nature: { icon: FaLeaf, color: '#22c55e', label: 'Nature' },
  savings: { icon: FaPiggyBank, color: '#ec4899', label: 'Savings' },
  cleaning: { icon: FaBroom, color: '#a16207', label: 'Cleaning' },
  vitamins: { icon: FaPills, color: '#e11d48', label: 'Vitamins' },
  'no-smoking': { icon: FaBanSmoking, color: '#ef4444', label: 'No smoking' },
  coffee: { icon: FaMugHot, color: '#92400e', label: 'Coffee' },
  prayer: { icon: FaHandsPraying, color: '#d97706', label: 'Prayer' },
  bed: { icon: FaBed, color: '#6366f1', label: 'Rest' },

  // ---- navigation & UI ----
  logo: { icon: FaCalendarCheck, color: '#ffffff', label: 'Habit Tracker' },
  today: { icon: FaSquareCheck, color: '#16a34a', label: 'Today' },
  month: { icon: FaRegCalendarDays, color: '#dc2626', label: 'Month' },
  stats: { icon: FaChartLine, color: '#2563eb', label: 'Stats' },
  badges: { icon: FaMedal, color: '#f59e0b', label: 'Badges' },
  settings: { icon: FaGear, color: '#64748b', label: 'Settings' },
  admin: { icon: FaUserShield, color: '#7c3aed', label: 'Admin' },
  users: { icon: FaUsers, color: null, label: 'Users' },
  sun: { icon: FaSun, color: '#f59e0b', label: 'Light' },
  moon: { icon: FaMoon, color: '#eab308', label: 'Dark' },
  desktop: { icon: FaDesktop, color: '#64748b', label: 'Auto' },
  calendar: { icon: FaRegCalendarDays, color: '#dc2626', label: 'Calendar' },
  bell: { icon: FaBell, color: '#f59e0b', label: 'Notifications' },
  save: { icon: FaFloppyDisk, color: '#2563eb', label: 'Save' },
  folder: { icon: FaFolderOpen, color: '#f59e0b', label: 'Open' },
  chart: { icon: FaChartColumn, color: '#8b5cf6', label: 'Chart' },
  install: { icon: FaMobileScreenButton, color: '#0ea5e9', label: 'Install' },
  lock: { icon: FaLock, color: '#eab308', label: 'Locked' },
  fire: { icon: FaFire, color: '#f97316', label: 'Streak' },
  'fire-light': { icon: FaFire, color: '#fde68a', label: 'Streak' },
  trash: { icon: FaTrashCan, color: null, label: 'Delete' },
  warning: { icon: FaTriangleExclamation, color: null, label: 'Warning' },
  logout: { icon: FaRightFromBracket, color: null, label: 'Sign out' },
  up: { icon: FaArrowUp, color: null, label: 'Up' },
  down: { icon: FaArrowDown, color: null, label: 'Down' },
  prev: { icon: FaChevronLeft, color: null, label: 'Previous' },
  next: { icon: FaChevronRight, color: null, label: 'Next' },
  tick: { icon: FaCheck, color: null, label: 'Done' },
  menu: { icon: FaEllipsisVertical, color: null, label: 'Menu' },
  'sidebar-collapse': { icon: TbLayoutSidebarLeftCollapse, color: null, label: 'Collapse sidebar' },
  'sidebar-expand': { icon: TbLayoutSidebarLeftExpand, color: null, label: 'Expand sidebar' },

  // ---- badges ----
  seedling: { icon: FaSeedling, color: '#22c55e', label: 'Seedling' },
  bolt: { icon: FaBolt, color: '#eab308', label: 'Bolt' },
  muscle: { icon: GiBiceps, color: '#f59e0b', label: 'Strength' },
  medal: { icon: FaMedal, color: '#f59e0b', label: 'Medal' },
  rocket: { icon: FaRocket, color: '#ef4444', label: 'Rocket' },
  crown: { icon: FaCrown, color: '#eab308', label: 'Crown' },
  footprints: { icon: FaShoePrints, color: '#a16207', label: 'Footprints' },
  target: { icon: FaBullseye, color: '#dc2626', label: 'Target' },
  hundred: { icon: TbNumber100Small, color: '#dc2626', label: '100' },
  trophy: { icon: FaTrophy, color: '#eab308', label: 'Trophy' },
  star: { icon: FaStar, color: '#facc15', label: 'Star' },
  stars: { icon: BsStars, color: '#f59e0b', label: 'Stars' },
} satisfies Record<string, IconDef>;

export type IconName = keyof typeof ICONS;

/** Icons offered when choosing a habit's icon. */
export const HABIT_ICON_CHOICES: IconName[] = [
  'check',
  'workout',
  'running',
  'walking',
  'cycling',
  'work',
  'reading',
  'book-open',
  'journal',
  'learning',
  'language',
  'code',
  'no-phone',
  'diet',
  'fruit',
  'water',
  'coffee',
  'vitamins',
  'no-smoking',
  'meditation',
  'prayer',
  'brain',
  'health',
  'sleep',
  'bed',
  'planning',
  'music',
  'guitar',
  'art',
  'nature',
  'savings',
  'cleaning',
];

/** Habits saved before icons existed stored an emoji; map the defaults onto icons. */
const LEGACY_EMOJI: Record<string, IconName> = {
  '🏋️': 'workout',
  '🏋': 'workout',
  '💼': 'work',
  '📚': 'reading',
  '📵': 'no-phone',
  '🥗': 'diet',
  '💧': 'water',
  '🧘': 'meditation',
  '🎓': 'learning',
  '🗓️': 'planning',
  '🗓': 'planning',
  '😴': 'sleep',
  '✅': 'check',
};

export const isIconName = (v: string): v is IconName => Object.prototype.hasOwnProperty.call(ICONS, v);

interface IconProps {
  name: IconName;
  size?: string | number;
  className?: string;
  style?: CSSProperties;
  /** Override the default colour. */
  color?: string;
  title?: string;
}

export default function Icon({ name, size = '1em', className, style, color, title }: IconProps) {
  const def: IconDef = ICONS[name];
  const C = def.icon;
  return (
    <C
      size={size}
      className={['ri', className].filter(Boolean).join(' ')}
      style={{ color: color ?? def.color ?? undefined, ...style }}
      aria-hidden={title ? undefined : true}
      title={title}
    />
  );
}

/** Renders a habit's icon. Unknown values (custom emoji from older data) are shown as text. */
export function HabitIcon({ value, size, className }: { value: string; size?: string | number; className?: string }) {
  const name = isIconName(value) ? value : LEGACY_EMOJI[value];
  if (name) return <Icon name={name} size={size} className={className} />;
  return (
    <span className={className} aria-hidden="true">
      {value}
    </span>
  );
}

/** Normalise a stored habit icon value to an icon name when possible. */
export function toHabitIconName(value: string): IconName | null {
  return isIconName(value) ? value : (LEGACY_EMOJI[value] ?? null);
}
