import { dayHeader, daysInMonth } from './dates'
import { Icon } from './Icon'

/** What a day holds: its name, and whether it is paid or still expected */
export type DayMark = { label: string; paid: boolean }

type MonthGridProps = {
  /** yyyy-mm */
  month: string
  today: string
  marks: Map<string, DayMark[]>
  selected: string | null
  onSelect: (day: string | null) => void
}

const NAMED = 2

/** A Sunday-first month; desktop days name what they hold, phone days show a tick for paid and a dot for expected. A tap picks a day, a second tap lets it go */
export function MonthGrid({ month, today, marks, selected, onSelect }: MonthGridProps) {
  const lead = new Date(`${month}-01T00:00:00Z`).getUTCDay()
  const days = Array.from({ length: daysInMonth(month) }, (_, i) => `${month}-${String(i + 1).padStart(2, '0')}`)

  return (
    <div className="grid grid-cols-7 gap-px overflow-hidden rounded-lg border border-border bg-divider">
      {['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'].map((d) => (
        <span key={d} aria-hidden="true" className="bg-surface py-1.5 text-center text-micro text-text-muted">
          {d}
        </span>
      ))}
      {Array.from({ length: lead }, (_, i) => (
        <span key={i} className="bg-surface" />
      ))}
      {days.map((day) => {
        const held = marks.get(day) ?? []
        return (
          <button
            key={day}
            type="button"
            aria-pressed={day === selected}
            aria-label={[dayHeader(day, today) + (day === today ? ', today' : ''), ...held.map((m) => `${m.label} ${m.paid ? 'paid' : 'expected'}`)].join(', ')}
            onClick={() => onSelect(day === selected ? null : day)}
            className={
              'flex min-h-12 min-w-0 cursor-pointer flex-col items-center gap-1 p-1 md:min-h-24 md:items-stretch ' +
              (day === selected ? 'bg-accent-tint' : 'bg-surface hover:bg-surface-hover')
            }
          >
            <span className={'flex size-6 items-center justify-center rounded-full text-label tabular-nums md:self-start ' + (day === today ? 'bg-accent font-semibold text-on-accent' : '')}>{Number(day.slice(8))}</span>
            <span aria-hidden="true" className="flex gap-0.5 md:hidden">
              {held.slice(0, 3).map((m, i) =>
                m.paid ? <Icon key={i} name="check" size={16} className="text-accent" /> : <span key={i} className="size-1.5 rounded-full bg-text-faint" />,
              )}
            </span>
            {held.slice(0, NAMED).map((m, i) => (
              <span key={i} aria-hidden="true" className="hidden w-full items-center gap-1 text-caption md:flex">
                {m.paid && <Icon name="check" size={16} className="shrink-0 text-accent" />}
                <span className={'truncate ' + (m.paid ? '' : 'text-text-muted')}>{m.label}</span>
              </span>
            ))}
            {held.length > NAMED && (
              <span aria-hidden="true" className="hidden text-caption text-text-muted md:block">
                +{held.length - NAMED} more
              </span>
            )}
          </button>
        )
      })}
    </div>
  )
}
