import { useLayoutEffect, useRef } from 'react'
import { monthLabel, monthName } from './dates'
import { Money } from './Money'

type MonthBarsProps = {
  /** Such as "By month", read out for the whole chart */
  label: string
  /** Oldest first; month is any day of it, amount never negative */
  months: { month: string; amount: number }[]
}

/** Months side by side, each with its exact amount over its bar; it scrolls sideways when they don't fit, starting at the newest */
export function MonthBars({ label, months }: MonthBarsProps) {
  const ref = useRef<HTMLDivElement>(null)
  const top = Math.max(...months.map((m) => m.amount))
  useLayoutEffect(() => {
    if (ref.current) ref.current.scrollLeft = ref.current.scrollWidth
  }, [])

  // relative keeps the read-out month names inside, which would widen the page otherwise
  return (
    <div ref={ref} role="group" aria-label={label} tabIndex={0} className="relative overflow-x-auto overscroll-x-contain [scrollbar-width:none]">
      <ol className="flex min-w-max gap-2 md:gap-1">
        {months.map(({ month, amount }) => (
          <li key={month} className="flex min-w-14 flex-1 flex-col items-center gap-1 md:min-w-12">
            <span className="sr-only">{monthLabel(month)}</span>
            <span className="flex h-36 w-full flex-col items-center justify-end gap-1">
              <Money amount={amount} className="text-micro text-text-muted" />
              {/* Leaves room above the tallest bar for its amount */}
              <span className="min-h-0.5 w-full shrink-0 rounded-t-sm bg-accent-chart" style={{ height: `${top > 0 ? (amount / top) * 85 : 0}%` }} />
            </span>
            <span aria-hidden="true" className="text-caption text-text-muted">
              {monthName(month)}
            </span>
          </li>
        ))}
      </ol>
    </div>
  )
}
