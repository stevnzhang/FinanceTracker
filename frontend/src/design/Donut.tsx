import { useState, type ReactNode } from 'react'
import { Icon } from './Icon'
import type { IconName } from './icons'
import type { SliceColor } from './slices'
import { useIsDesktop } from './useIsDesktop'

export type Slice = {
  key: string
  name: string
  amount: number
  /** One of SLICES, or SLICE_OTHER for what is left over */
  color: SliceColor
  /** Drawn on the slice where it is long enough to hold it */
  icon?: IconName
}

type DonutProps = {
  slices: Slice[]
  /** What the middle says; a slice while it is pointed at or tapped, null otherwise */
  children: (slice: Slice | null) => ReactNode
}

const RADIUS = 42
const AROUND = 2 * Math.PI * RADIUS
const GAP = 1.5
// The shortest slice an icon fits on, in the ring's own units
const ICON_ROOM = 8

/** Parts of a whole; the list beside it holds the same figures, so screen readers skip the ring */
export function Donut({ slices, children }: DonutProps) {
  const desktop = useIsDesktop()
  const [picked, setPicked] = useState<string | null>(null)
  const whole = slices.reduce((sum, s) => sum + s.amount, 0)
  const gap = slices.length > 1 ? GAP : 0
  const arcs = slices.map((s, i) => ({
    ...s,
    length: (s.amount / whole) * AROUND,
    start: (slices.slice(0, i).reduce((sum, x) => sum + x.amount, 0) / whole) * AROUND,
  }))

  return (
    <div className="relative mx-auto aspect-square w-donut max-w-full md:w-donut-wide">
      <svg aria-hidden="true" viewBox="0 0 100 100" className="size-full -rotate-90" onPointerLeave={() => setPicked(null)}>
        {arcs.map((s) => (
          <circle
            key={s.key}
            cx="50"
            cy="50"
            r={RADIUS}
            fill="none"
            stroke={s.color.fill}
            strokeWidth={14}
            // A sliver stays visible, however small
            strokeDasharray={`${Math.max(0.6, s.length - gap)} ${AROUND}`}
            strokeDashoffset={-s.start - gap / 2}
            className={'cursor-pointer transition-opacity ' + (picked !== null && picked !== s.key ? 'opacity-40' : '')}
            onPointerEnter={(e) => e.pointerType === 'mouse' && setPicked(s.key)}
            onClick={() => setPicked(s.key)}
          />
        ))}
      </svg>
      {arcs.map((s) => {
        if (!s.icon || s.length - gap < ICON_ROOM) return null
        // Clockwise from the top
        const angle = ((s.start + s.length / 2) / AROUND) * 2 * Math.PI
        return (
          <span
            key={s.key}
            className={'pointer-events-none absolute -translate-1/2 transition-opacity ' + (picked !== null && picked !== s.key ? 'opacity-40' : '')}
            style={{ color: s.color.ink, left: `${50 + RADIUS * Math.sin(angle)}%`, top: `${50 - RADIUS * Math.cos(angle)}%` }}
          >
            <Icon name={s.icon} size={desktop ? 22 : 18} />
          </span>
        )
      })}
      <div className="pointer-events-none absolute inset-0 flex flex-col items-center justify-center gap-0.5 px-14 text-center md:px-20">
        {children(slices.find((s) => s.key === picked) ?? null)}
      </div>
    </div>
  )
}
