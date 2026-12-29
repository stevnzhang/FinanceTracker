import type { ReactNode } from 'react'
import { Icon } from './Icon'
import type { IconName } from './icons'

type ArcProps = {
  /** How much is used, 0 to 1 */
  share: number
  /** Past the whole: the ring fills in red */
  over?: boolean
}

function Arc({ share, over = false, width }: ArcProps & { width: number }) {
  const radius = 50 - width
  const around = 2 * Math.PI * radius
  const length = (over ? 1 : Math.min(1, Math.max(0, share))) * around
  const circle = { cx: 50, cy: 50, r: radius, fill: 'none', strokeWidth: width }
  return (
    <svg aria-hidden="true" viewBox="0 0 100 100" className="size-full -rotate-90">
      <circle {...circle} className="stroke-border" />
      {length > 0 && <circle {...circle} strokeLinecap={over ? 'butt' : 'round'} strokeDasharray={`${length} ${around}`} className={over ? 'stroke-danger' : 'stroke-accent-chart'} />}
    </svg>
  )
}

/** How much of one amount is used; the text in and under it says the same, so screen readers skip the ring */
export function Ring({ share, over = false, children }: ArcProps & { children: ReactNode }) {
  return (
    <div className="relative mx-auto aspect-square w-ring max-w-full">
      <Arc share={share} over={over} width={7} />
      {over && (
        <span aria-hidden="true" className="absolute top-0 left-1/2 flex size-7 -translate-x-1/2 items-center justify-center rounded-full border-2 border-surface bg-danger text-label font-bold text-on-accent">
          !
        </span>
      )}
      <div className="absolute inset-0 flex flex-col items-center justify-center gap-0.5 px-8 text-center">{children}</div>
    </div>
  )
}

/** The same ring small, for a row or a button; with an icon it takes the place of the category's circle */
export function MiniRing({ icon, ...arc }: ArcProps & { icon?: IconName }) {
  return (
    <span className={'relative inline-flex shrink-0 ' + (icon ? 'size-11' : 'size-6')}>
      <Arc {...arc} width={icon ? 7 : 12} />
      {icon && (
        <span className="absolute inset-0 flex items-center justify-center text-accent">
          <Icon name={icon} size={18} />
        </span>
      )}
    </span>
  )
}
