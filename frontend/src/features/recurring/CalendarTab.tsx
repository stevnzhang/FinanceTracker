import { useState } from 'react'
import { Button } from '../../design/Button'
import { addMonths, monthLabel, shortDay } from '../../design/dates'
import { Icon } from '../../design/Icon'
import { LoadError } from '../../design/LoadError'
import { MonthGrid, type DayMark } from '../../design/MonthGrid'
import { LIST_CARD } from '../../design/patterns'
import { Skeleton } from '../../design/Skeleton'
import { Money } from '../../design/Money'
import { useToday } from '../ledger/useLedger'
import { isNeutral, useRecurringCalendar, type Recurring } from './useRecurring'

/** A month with what was paid ticked and what is still expected */
export function CalendarTab({ data, onOpen }: { data: Recurring; onOpen: (key: string) => void }) {
  const today = useToday()
  const [month, setMonth] = useState(today.slice(0, 7))
  const [selected, setSelected] = useState<string | null>(null)
  const calendar = useRecurringCalendar(month)
  const items = new Map(data.items.map((i) => [i.key, i]))
  const step = (by: number) => {
    setMonth(addMonths(`${month}-01`, by).slice(0, 7))
    setSelected(null)
  }

  const entries = (calendar.data ?? []).filter((e) => e.date.startsWith(month) && items.has(e.key))
  const marks = new Map<string, DayMark[]>()
  for (const e of entries) marks.set(e.date, [...(marks.get(e.date) ?? []), { label: items.get(e.key)!.name, paid: e.paid }])
  const listed = selected ? entries.filter((e) => e.date === selected) : entries

  return (
    <div className="flex flex-col gap-4">
      <div className="flex items-center justify-between md:justify-start md:gap-4">
        <Button variant="quiet" aria-label="Previous month" onClick={() => step(-1)}>
          ‹
        </Button>
        <span aria-live="polite" className="text-heading font-semibold">
          {monthLabel(`${month}-01`)}
        </span>
        <Button variant="quiet" aria-label="Next month" onClick={() => step(1)}>
          ›
        </Button>
      </div>
      {calendar.isError && !calendar.data ? (
        <LoadError busy={calendar.isFetching} onRetry={() => void calendar.refetch()} />
      ) : !calendar.data ? (
        <Skeleton className="h-64 w-full rounded-lg" />
      ) : (
        <>
          <MonthGrid month={month} today={today} marks={marks} selected={selected} onSelect={setSelected} />
          {listed.length === 0 ? (
            <p className="px-0.5 text-label text-text-muted">Nothing {selected ? 'that day' : 'this month'}</p>
          ) : (
            <div className={LIST_CARD + ' divide-y divide-divider'}>
              {listed.map((e) => {
                const item = items.get(e.key)!
                return (
                  <button
                    key={e.key + e.date}
                    type="button"
                    onClick={() => onOpen(e.key)}
                    className="flex min-h-14 w-full cursor-pointer items-center gap-3 px-4 py-2 text-left text-body text-text hover:bg-surface-hover"
                  >
                    <span className="flex w-5 justify-center">{e.paid && <Icon name="check" size={18} className="text-accent" />}</span>
                    <span className="flex min-w-0 flex-1 flex-col">
                      <span className="truncate font-medium">{item.name}</span>
                      <span className="text-caption text-text-muted">{e.paid ? 'Paid' : 'Expected'} {shortDay(e.date, today)}</span>
                    </span>
                    <Money amount={e.amount} signed={item.type === 'Income'} transfer={isNeutral(item.type)} className="font-semibold" />
                  </button>
                )
              })}
            </div>
          )}
        </>
      )}
    </div>
  )
}
