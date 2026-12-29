import { useEffect, useRef, useState } from 'react'
import { MonthButton } from '../../design/DatePicker'
import { moneyText } from '../../design/moneyText'
import { periodLabel, periodShort, type PeriodKind, type SpendingPeriod } from './useSpending'

type PeriodStripProps = {
  by: PeriodKind
  periods: SpendingPeriod[]
  /** The first day of the period on show */
  selected: string
  today: string
  onPick: (from: string) => void
}

/** A small button per period, income beside spending, oldest at the left; arrows or a swipe move along when they don't all fit */
export function PeriodStrip({ by, periods, selected, today, onPick }: PeriodStripProps) {
  const strip = useRef<HTMLDivElement>(null)
  // Each pair has its own scale, or one payday week would flatten all the others; money coming back shows as no bar
  const height = (amount: number, p: SpendingPeriod) => (amount > 0 ? `max(2px, ${(amount / Math.max(p.income, p.spending)) * 100}%)` : '0')

  // Whether there is more to either side
  const [more, setMore] = useState({ before: false, after: false })
  const measure = () => {
    const row = strip.current
    if (row) setMore({ before: row.scrollLeft > 1, after: row.scrollLeft + row.clientWidth < row.scrollWidth - 1 })
  }
  const overflowing = more.before || more.after
  const move = (way: 1 | -1) => strip.current?.scrollBy({ left: way * strip.current.clientWidth * 0.8, behavior: 'smooth' })

  // Only when another kind of period opens, or the arrows come and take their room, so a tapped one never moves under the thumb
  useEffect(() => {
    const row = strip.current
    const button = row?.querySelector<HTMLElement>('[aria-pressed=true]')
    if (row && button) row.scrollLeft = button.offsetLeft - (row.clientWidth - button.offsetWidth) / 2
    measure()
    window.addEventListener('resize', measure)
    return () => window.removeEventListener('resize', measure)
  }, [by, overflowing])

  return (
    <div className="flex items-center">
      {overflowing && (
        <MonthButton label="Earlier" disabled={!more.before} onClick={() => move(-1)}>
          ‹
        </MonthButton>
      )}
      <div ref={strip} role="group" aria-label="Periods" onScroll={measure} className="relative flex min-w-0 gap-2 overflow-x-auto overscroll-x-contain py-1 [scrollbar-width:none]">
        {periods.map((p) => {
          const on = p.from === selected
          return (
            <button
              key={p.from}
              type="button"
              aria-pressed={on}
              aria-label={`${periodLabel(by, p.from, today)}, income ${moneyText(p.income)}, spending ${moneyText(p.spending)}`}
              onClick={() => onPick(p.from)}
              className={
                'flex w-17 shrink-0 cursor-pointer flex-col items-center gap-1.5 rounded-lg border px-1 pt-2.5 pb-2 ' +
                (on ? 'border-accent bg-accent-tint' : 'border-border bg-surface hover:bg-surface-hover')
              }
            >
              <span className="flex h-11 w-full items-end justify-center gap-1">
                <span className={'w-3 rounded-t-sm ' + (on ? 'bg-accent-chart' : 'bg-accent-soft')} style={{ height: height(p.income, p) }} />
                <span className={'w-3 rounded-t-sm ' + (on ? 'bg-chart-today' : 'bg-chart-usual')} style={{ height: height(p.spending, p) }} />
              </span>
              <span className={'text-caption whitespace-nowrap ' + (on ? 'font-semibold text-text' : 'text-text-muted')}>{periodShort(by, p.from, today)}</span>
            </button>
          )
        })}
      </div>
      {overflowing && (
        <MonthButton label="Later" disabled={!more.after} onClick={() => move(1)}>
          ›
        </MonthButton>
      )}
    </div>
  )
}
