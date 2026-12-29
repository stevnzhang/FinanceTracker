import { Link } from 'react-router'
import { addDays, weekStart } from '../../design/dates'
import { LoadError } from '../../design/LoadError'
import { LIST_CARD } from '../../design/patterns'
import { WeekStrip, type WeekDay } from '../../design/WeekStrip'
import { useToday } from '../ledger/useLedger'
import { useRecurringCalendar, type Recurring } from './useRecurring'

/** Phone: this week and the next at a glance, paid or still expected; a tap opens the month */
export function TwoWeeksCard({ data }: { data: Recurring }) {
  const today = useToday()
  const start = weekStart(today)
  // The two weeks can run into another month; the same month twice is one request
  const months = [useRecurringCalendar(start.slice(0, 7)), useRecurringCalendar(addDays(start, 13).slice(0, 7))]
  const failed = months.filter((m) => m.isError && !m.data)
  if (failed.length > 0) return <LoadError busy={failed.some((m) => m.isFetching)} onRetry={() => failed.forEach((m) => void m.refetch())} />

  const income = new Set(data.items.filter((i) => i.type === 'Income').map((i) => i.key))
  const marks = new Map<string, WeekDay>()
  for (const e of months.flatMap((m) => m.data ?? [])) {
    const { due, payday } = marks.get(e.date) ?? { due: false, payday: false }
    marks.set(e.date, { due: due || !income.has(e.key), payday: payday || income.has(e.key) })
  }
  return (
    <Link to="/recurring?tab=calendar" className={LIST_CARD + ' block px-2 py-3 text-text no-underline active:bg-surface-subtle'}>
      <WeekStrip today={today} marks={marks} />
      <span className="sr-only">Open the calendar</span>
    </Link>
  )
}
