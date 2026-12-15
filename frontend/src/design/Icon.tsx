import { ICONS, type IconName } from './icons'

type IconProps = { name: IconName; size?: 16 | 18 | 20 | 22; className?: string }

/** Decorative: always sits next to a text label or inside a labelled control */
export function Icon({ name, size = 20, className }: IconProps) {
  return (
    <svg
      aria-hidden="true"
      width={size}
      height={size}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth={1.8}
      strokeLinecap="round"
      strokeLinejoin="round"
      className={'shrink-0 ' + (className ?? '')}
    >
      {ICONS[name].map((d) => (
        <path key={d} d={d} />
      ))}
    </svg>
  )
}
