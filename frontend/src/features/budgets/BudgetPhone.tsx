import { useEffect, useRef, type ReactNode } from 'react'
import { CategoryIcon } from '../../design/CategoryIcon'
import { monthLabel, monthName } from '../../design/dates'
import { Icon } from '../../design/Icon'
import { iconOf, type IconName } from '../../design/icons'
import { Money } from '../../design/Money'
import { LIST_CARD } from '../../design/patterns'
import { MiniRing } from '../../design/Ring'
import { ShareBar } from '../../design/ShareBar'
import { Skeleton } from '../../design/Skeleton'
import type { Category } from '../quick-add/useQuickAddData'
import type { Row } from './BudgetPage'
import { BudgetStatus, Left } from './BudgetStatus'
import { PerDay } from './BudgetSummary'
import { useBudgetMonths, type Budget } from './useBudget'

const ICONS_SHOWN = 6

type BudgetPhoneProps = {
  budget: Budget
  spending: Row
  bills: Row
  /** The limited categories */
  limited: Row[]
  rest: Row
  names: Map<string, Category>
  month: string
  today: string
  restOpen: boolean
  onRest: () => void
  onMonth: (month: string) => void
  onOpen: (row: Row) => void
  /** A category inside Everything Else; null is Uncategorized */
  onOpenInRest: (categoryId: string | null) => void
  /** Under the list, such as Add budget */
  children?: ReactNode
}

/** The phone's Budget: a strip of months, how the month is doing, then a card for each budget */
export function BudgetPhone({ budget, spending, bills, limited, rest, names, month, today, restOpen, onRest, onMonth, onOpen, onOpenInRest, children }: BudgetPhoneProps) {
  const { total, perDay, unbudgeted } = budget
  return (
    <div className="flex flex-col gap-4">
      <MonthStrip month={month} today={today} onMonth={onMonth} />
      <section aria-label="This budget" className={LIST_CARD}>
        <div className="flex flex-col gap-3 p-4">
          {total.budgeted === null ? <p className="text-body text-text-muted">Set your income and bills to see what is left</p> : <BudgetStatus budget={budget} today={today} />}
          {total.budgeted !== null && (
            <div className="flex flex-col gap-1.5">
              <ShareBar share={total.budgeted > 0 ? total.actual / total.budgeted : 0} className="h-2.5" />
              <span className="flex justify-between text-label text-text-muted">
                <span>
                  <Money amount={total.actual} className="text-text" /> spent
                </span>
                <span>
                  <Money amount={total.budgeted} /> budget
                </span>
              </span>
            </div>
          )}
        </div>
        <div className="divide-y divide-divider border-t border-divider">
          <Line row={spending} onOpen={onOpen} chip />
          <Line row={bills} onOpen={onOpen} />
        </div>
        {perDay !== null && perDay > 0 && <PerDay amount={perDay} today={today} short className="bg-surface-subtle px-4 py-2.5 text-center text-label text-text-secondary" />}
      </section>
      <section className="flex flex-col gap-2">
        <h2 className="px-0.5 text-heading font-semibold">Spending</h2>
        {limited.length > 0 && (
          <div className={LIST_CARD + ' divide-y divide-divider'}>
            {limited.map((row) => (
              <Line key={row.key} row={row} onOpen={onOpen} />
            ))}
          </div>
        )}
        <div className={LIST_CARD}>
          <button type="button" aria-expanded={restOpen} onClick={onRest} className="flex w-full cursor-pointer flex-col gap-2 px-4 py-3 text-left active:bg-surface-subtle">
            <LineContent row={rest} end="chevronDown" turned={restOpen} />
            {!restOpen && unbudgeted.length > 0 && (
              <span aria-hidden="true" className="flex pl-14">
                {unbudgeted.slice(0, ICONS_SHOWN).map((c) => (
                  <span key={c.categoryId ?? ''} className="-mr-2 rounded-full border-2 border-surface">
                    <CategoryIcon icon={iconOf(names.get(c.categoryId ?? ''))} size="menu" />
                  </span>
                ))}
              </span>
            )}
          </button>
          {restOpen && <RestList unbudgeted={unbudgeted} names={names} onOpen={onOpenInRest} className="border-t border-divider bg-surface-hover px-4" />}
        </div>
        {children}
      </section>
    </div>
  )
}

type RestListProps = {
  unbudgeted: Budget['unbudgeted']
  names: Map<string, Category>
  onOpen: (categoryId: string | null) => void
  className?: string
}

/** The categories that spend from Everything Else */
export function RestList({ unbudgeted, names, onOpen, className = '' }: RestListProps) {
  return (
    <div className={'divide-y divide-divider ' + className}>
      {unbudgeted.length === 0 && <p className="py-3 text-body text-text-muted">No spending</p>}
      {unbudgeted.map(({ categoryId, actual }) => {
        const category = names.get(categoryId ?? '')
        return (
          <button
            key={categoryId ?? ''}
            type="button"
            onClick={() => onOpen(categoryId)}
            className="flex min-h-14 w-full cursor-pointer items-center gap-3 py-2 text-left text-body hover:bg-surface-hover"
          >
            <CategoryIcon icon={iconOf(category)} size="row" />
            <span className="min-w-0 flex-1 truncate font-medium">{category?.name ?? 'Uncategorized'}</span>
            <Money amount={actual} className="font-semibold" />
            <Icon name="chevronRight" size={18} className="text-chevron" />
          </button>
        )
      })}
    </div>
  )
}

function Line({ row, onOpen, chip }: { row: Row; onOpen: (row: Row) => void; chip?: boolean }) {
  return (
    <button type="button" onClick={() => onOpen(row)} className="w-full cursor-pointer px-4 py-3 text-left active:bg-surface-subtle">
      <LineContent row={row} end="chevronRight" chip={chip} />
    </button>
  )
}

/** The ring with its icon, what is spent under the name, and what is left */
function LineContent({ row, end, turned = false, chip = false }: { row: Row; end: IconName; turned?: boolean; chip?: boolean }) {
  const { budgeted, actual, remaining } = row
  return (
    <span className="flex w-full items-center gap-3">
      <MiniRing icon={row.icon} share={budgeted ? actual / budgeted : 0} over={remaining !== null && remaining < 0} />
      <span className="flex min-w-0 flex-1 flex-col">
        <span className="truncate text-body font-medium">{row.name}</span>
        <span className="text-label text-text-muted">
          <Money amount={actual} /> {row.key === 'bills' ? 'paid' : 'spent'}
        </span>
      </span>
      {remaining !== null && (
        <Left amount={remaining} className={'text-body font-semibold ' + (chip && remaining >= 0 ? 'rounded-md bg-accent-tint px-2 py-0.5 text-accent-strong' : '')} />
      )}
      <Icon name={end} size={18} className={'text-chevron transition-transform ' + (turned ? 'rotate-180' : '')} />
    </span>
  )
}

/** A button per month with how much of its budget is spent, newest at the right */
function MonthStrip({ month, today, onMonth }: { month: string; today: string; onMonth: (month: string) => void }) {
  const months = useBudgetMonths(today).data
  const strip = useRef<HTMLDivElement>(null)
  const loaded = months !== undefined
  // Only once, so a tapped month never moves under the thumb
  useEffect(() => {
    const row = strip.current
    const button = row?.querySelector<HTMLElement>('[aria-pressed=true]')
    if (row && button) row.scrollLeft = button.offsetLeft - (row.clientWidth - button.offsetWidth) / 2
  }, [loaded])

  if (!months) return <Skeleton className="h-20 w-full rounded-lg" />
  return (
    <div ref={strip} role="group" aria-label="Months" className="relative -mx-4 flex gap-2 overflow-x-auto overscroll-x-contain px-4 [scrollbar-width:none]">
      {months.map((m) => {
        const key = m.month.slice(0, 7)
        const on = key === month
        return (
          <button
            key={key}
            type="button"
            aria-pressed={on}
            aria-label={monthLabel(m.month)}
            onClick={() => onMonth(key)}
            className={'flex w-17 shrink-0 cursor-pointer flex-col items-center gap-1.5 rounded-lg border px-1 pt-2.5 pb-2 ' + (on ? 'border-accent bg-accent-tint' : 'border-border bg-surface')}
          >
            <MiniRing share={m.budgeted ? m.actual / m.budgeted : 0} over={m.budgeted !== null && m.actual > m.budgeted} />
            <span className={'text-caption ' + (on ? 'font-semibold text-text' : 'text-text-muted')}>{monthName(m.month)}</span>
          </button>
        )
      })}
    </div>
  )
}
