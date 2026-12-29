import { addDays, dayHeader, weekStart } from './dates'

export type WeekDay = { due: boolean; payday: boolean }

type WeekStripProps = {
  today: string
  /** By day; a day without anything can be left out */
  marks: Map<string, WeekDay>
}

/** Phone: this week over the next one, a dot under a day with something due and a $ at the corner of a payday */
export function WeekStrip({ today, marks }: WeekStripProps) {
  const start = weekStart(today)
  return (
    <span className="grid w-full grid-cols-7 gap-y-2">
      {['S', 'M', 'T', 'W', 'T', 'F', 'S'].map((d, i) => (
        <span key={i} aria-hidden="true" className="text-center text-micro text-text-muted">
          {d}
        </span>
      ))}
      {Array.from({ length: 14 }, (_, i) => {
        const day = addDays(start, i)
        const mark = marks.get(day)
        return (
          <span key={day} className="flex flex-col items-center gap-0.5">
            {mark && <span className="sr-only">{[dayHeader(day, today), mark.payday && 'payday', mark.due && 'something due'].filter(Boolean).join(', ')}. </span>}
            <span
              aria-hidden="true"
              className={'relative flex size-8 items-center justify-center rounded-full text-body tabular-nums ' + (day === today ? 'bg-accent font-semibold text-on-accent' : '')}
            >
              {Number(day.slice(8))}
              {mark?.payday && (
                <span className="absolute -top-1 -right-1.5 flex size-4 items-center justify-center rounded-full bg-accent ring-2 ring-surface text-micro font-semibold text-on-accent">$</span>
              )}
            </span>
            <span aria-hidden="true" className={'size-1.5 rounded-full ' + (mark?.due ? 'bg-accent' : '')} />
          </span>
        )
      })}
    </span>
  )
}
