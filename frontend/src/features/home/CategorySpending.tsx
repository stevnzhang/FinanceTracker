import { Link } from 'react-router'
import { shortDay } from '../../design/dates'
import { LIST_CARD } from '../../design/patterns'
import { Money } from '../../design/Money'
import { StatTile } from '../../design/StatTile'
import { useIsDesktop } from '../../design/useIsDesktop'
import { UsualBar } from '../../design/UsualBar'
import type { Limit } from '../budgets/useLimits'
import type { Category } from '../quick-add/useQuickAddData'
import { CategoryComparison } from './Comparison'
import { transactionsLink, type Drill, type TrendCategory } from './useHome'

type CategorySpendingProps = {
  spending: TrendCategory[]
  limits: Limit[]
  month: string
  isCurrent: boolean
  today: string
  categories: Map<string, Category>
  onOpen: (drill: Drill) => void
}

/** The month's categories against their limit or usual, flexible ones first and the largest at the top: tiles on desktop, rows on phones */
export function CategorySpending({ spending, limits, month, isCurrent, today, categories, onOpen }: CategorySpendingProps) {
  const desktop = useIsDesktop()
  const limitOf = new Map(limits.map((l) => [l.categoryId, l]))
  // A category with a limit shows even before anything is spent in it
  const unspent = limits
    .filter((l) => !spending.some((c) => c.categoryId === l.categoryId))
    .map((l) => ({ categoryId: l.categoryId, amount: 0, usual: null, difference: null }))
  const rows = [...spending, ...unspent]
    .map((c) => {
      const limit = limitOf.get(c.categoryId ?? '')
      const category = categories.get(c.categoryId ?? '')
      const isFixed = category?.isFixed ?? false
      const drill: Drill = c.categoryId ? { kind: 'category', id: c.categoryId } : { kind: 'flexible' }
      return {
        id: c.categoryId,
        drill,
        isFixed,
        name: category?.name ?? 'Uncategorized',
        // Money back reads as money in, so it carries a plus instead of a minus
        amount: c.amount < 0 ? -c.amount : c.amount,
        signed: c.amount < 0,
        bar: limit ? (
          <UsualBar amount={c.amount} usual={limit.limit} past="bg-danger" />
        ) : (
          c.usual !== null && c.usual > 0 && c.amount >= 0 && <UsualBar amount={c.amount} usual={c.usual} />
        ),
        comparison: limit ? <LimitText limit={limit} /> : <CategoryComparison category={c} waiting={isCurrent && isFixed} />,
        note:
          c.amount < 0 ? (
            'Money back'
          ) : c.usual === null ? null : (
            <>
              Usually {c.usual > 0 ? <Money amount={c.usual} /> : 'nothing'}
              {isCurrent && !isFixed && ` by ${shortDay(today, today)}`}
            </>
          ),
      }
    })
    .sort((a, b) => Number(a.isFixed) - Number(b.isFixed))

  if (rows.length === 0) return <p className={LIST_CARD + ' px-4 py-6 text-center text-body text-text-muted'}>No spending this month</p>

  if (desktop)
    return (
      <div className="grid gap-3.5 lg:grid-cols-2">
        {rows.map((r) => (
          <StatTile
            key={r.id}
            label={r.name}
            tag={r.isFixed ? 'Fixed' : undefined}
            amount={r.amount}
            signed={r.signed}
            comparison={r.comparison}
            bar={r.bar}
            note={r.note}
            onClick={() => onOpen(r.drill)}
          />
        ))}
      </div>
    )

  return (
    <div className={LIST_CARD + ' divide-y divide-divider'}>
      {rows.map((r) => (
        <Link key={r.id} to={transactionsLink(r.drill, month)} className="flex items-center gap-3 px-4 py-3 text-text no-underline">
          <span className="flex min-w-0 flex-1 flex-col gap-1">
            <span className="flex items-baseline justify-between gap-2 text-body">
              <span className="min-w-0 truncate font-medium">
                {r.name}
                {r.isFixed && <span className="ml-1.5 text-micro font-normal text-text-muted">Fixed</span>}
              </span>
              <Money amount={r.amount} signed={r.signed} className="font-semibold" />
            </span>
            {r.bar}
            <span className="flex flex-wrap justify-between gap-x-2 text-caption text-text-muted">
              <span>{r.note}</span>
              {r.comparison}
            </span>
          </span>
          <span aria-hidden="true" className="text-title text-chevron">
            ›
          </span>
        </Link>
      ))}
    </div>
  )
}

/** "$40.00 left of $200.00", or "$12.50 over $200.00" */
function LimitText({ limit }: { limit: Limit }) {
  const over = limit.left < 0
  return (
    <span className={`ml-auto shrink-0 text-caption font-medium ${over ? 'text-danger' : 'text-text-secondary'}`}>
      <Money amount={Math.abs(limit.left)} /> {over ? 'over' : 'left of'} <Money amount={limit.limit} />
    </span>
  )
}
