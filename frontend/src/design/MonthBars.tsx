import { useLayoutEffect, useRef } from 'react'
import { monthLabel, monthName } from './dates'
import { Money } from './Money'

type MonthBarsProps = {
  /** Such as "By month", read out for the whole chart */
  label: string
  /** Oldest first; month is any day of it, an amount below zero shows no bar */
  months: { month: string; amount: number }[]
  /** The month on show, as one of months; with onSelect every month is a button */
  selected?: string
  onSelect?: (month: string) => void
}

/** Months side by side, each with its exact amount over its bar; it scrolls sideways when they don't fit, starting at the newest */
export function MonthBars({ label, months, selected, onSelect }: MonthBarsProps) {
  const ref = useRef<HTMLDivElement>(null)
  const top = Math.max(...months.map((m) => m.amount))
  useLayoutEffect(() => {
    if (ref.current) ref.current.scrollLeft = ref.current.scrollWidth
  }, [])

  // relative keeps the read-out month names inside, which would widen the page otherwise
  return (
    <div ref={ref} role="group" aria-label={label} tabIndex={0} className="relative overflow-x-auto overscroll-x-contain [scrollbar-width:none]">
      <ol className="flex min-w-max gap-2 md:gap-1">
        {months.map(({ month, amount }) => {
          const muted = onSelect && month !== selected
          const bar = (
            <>
              <span className="sr-only">{monthLabel(month)}</span>
              <span className="flex h-36 w-full flex-col items-center justify-end gap-1">
                <Money amount={amount} className={'text-micro ' + (onSelect && !muted ? 'font-semibold text-text' : 'text-text-muted')} />
                {/* Leaves room above the tallest bar for its amount */}
                <span
                  className={'min-h-0.5 w-full shrink-0 rounded-t-sm ' + (muted ? 'bg-accent-soft' : 'bg-accent-chart')}
                  style={{ height: `${top > 0 ? (Math.max(0, amount) / top) * 85 : 0}%` }}
                />
              </span>
              <span aria-hidden="true" className={'text-caption ' + (onSelect && !muted ? 'rounded-full bg-accent-tint px-2.5 font-semibold text-accent-strong' : 'text-text-muted')}>
                {monthName(month)}
              </span>
            </>
          )
          return (
            <li key={month} className="flex min-w-14 flex-1">
              {onSelect ? (
                <button
                  type="button"
                  aria-pressed={!muted}
                  onClick={() => onSelect(month)}
                  className="flex w-full cursor-pointer flex-col items-center gap-1 rounded-sm hover:bg-surface-hover"
                >
                  {bar}
                </button>
              ) : (
                <span className="flex w-full flex-col items-center gap-1">{bar}</span>
              )}
            </li>
          )
        })}
      </ol>
    </div>
  )
}
