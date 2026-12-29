import { useLayoutEffect, useRef, useState, type ReactNode } from 'react'
import { dayHeader } from './dates'

type DayStripProps = {
  /** Consecutive days from today, as many as could fit; due holds a DueCard for each thing expected */
  days: { date: string; due?: ReactNode }[]
  today: string
}

// A day's width with room for an amount such as −$12,345.00, and the gap between days
const DAY = 76
const GAP = 4

/** Desktop: one row from today, as many days as fit the width, with what is expected on each */
export function DayStrip({ days, today }: DayStripProps) {
  const list = useRef<HTMLOListElement>(null)
  const [fits, setFits] = useState(7)
  useLayoutEffect(() => {
    const observer = new ResizeObserver(([entry]) => setFits(Math.max(1, Math.floor((entry.contentRect.width + GAP) / (DAY + GAP)))))
    observer.observe(list.current!)
    return () => observer.disconnect()
  }, [])

  return (
    <ol ref={list} className="grid auto-cols-fr grid-flow-col gap-1 rounded-lg border border-border bg-surface px-2 py-3">
      {days.slice(0, fits).map(({ date, due }) => (
        <li key={date} className="flex min-w-0 flex-col items-center gap-1">
          <span className="sr-only">{dayHeader(date, today) + (date === today ? ', today' : '')}</span>
          <span aria-hidden="true" className="text-micro text-text-muted">
            {'SMTWTFS'[new Date(`${date}T00:00:00Z`).getUTCDay()]}
          </span>
          <span
            aria-hidden="true"
            className={'flex size-8 items-center justify-center rounded-full text-body tabular-nums ' + (date === today ? 'bg-accent font-semibold text-on-accent' : '')}
          >
            {Number(date.slice(8))}
          </span>
          {due}
        </li>
      ))}
    </ol>
  )
}
