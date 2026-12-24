import { Link } from 'react-router'
import { Drawer } from '../../design/Drawer'
import { monthLabel, shortDay } from '../../design/dates'
import { LoadError } from '../../design/LoadError'
import { Money } from '../../design/Money'
import { SkeletonRow } from '../../design/Skeleton'
import { useAccounts, usePayees } from '../ledger/useLedger'
import type { Category } from '../quick-add/useQuickAddData'
import { MoreRows } from '../transactions/TransactionListParts'
import { transactionsLink, useDrill, type Drill, type Summary } from './useHome'

const TITLES = { flexible: 'Flexible spending', fixed: 'Fixed spending', total: 'Total spending', income: 'Income' }

type DrillDownProps = {
  drill: Drill | null
  onClose: () => void
  month: string
  from: string
  to: string
  today: string
  summary: Summary
  categories: Map<string, Category>
}

/** Desktop: the transactions a figure on Home adds up, beside the page */
export function DrillDown({ drill, onClose, month, today, summary, categories, ...range }: DrillDownProps) {
  return (
    <Drawer
      open={drill !== null}
      onClose={onClose}
      title={!drill ? '' : drill.kind === 'category' ? (categories.get(drill.id)?.name ?? 'Category') : TITLES[drill.kind]}
      subtitle={monthLabel(`${month}-01`)}
      footer={
        drill && (
          <Link
            to={transactionsLink(drill, month)}
            className="flex h-10 items-center justify-center rounded-md border border-border-control text-body font-semibold text-accent no-underline hover:bg-surface-hover"
          >
            Open in Transactions
          </Link>
        )
      }
    >
      {drill && (
        <>
          <Money amount={figure(drill, summary)} className="text-figure font-bold" />
          <Rows drill={drill} {...range} today={today} categories={categories} />
        </>
      )}
    </Drawer>
  )
}

/** The figure that was clicked, as the server worked it out */
function figure(drill: Drill, s: Summary) {
  if (drill.kind === 'category') return s.spendingByCategory.find((c) => c.categoryId === drill.id)?.amount ?? 0
  return { flexible: s.flexibleSpending, fixed: s.fixedSpending, total: s.spending, income: s.income }[drill.kind]
}

/** One row per line, so a split transaction shows only the part this figure counts */
function Rows({ drill, from, to, today, categories }: { drill: Drill; from: string; to: string; today: string; categories: Map<string, Category> }) {
  const list = useDrill(drill, from, to)
  const accounts = useAccounts()
  const payees = usePayees()

  if (list.isError || accounts.isError || payees.isError)
    return (
      <LoadError
        busy={list.isFetching || accounts.isFetching || payees.isFetching}
        onRetry={() => {
          void list.refetch()
          void accounts.refetch()
          void payees.refetch()
        }}
      />
    )
  if (!list.data || !accounts.data || !payees.data)
    return (
      <div className="-mx-3 flex flex-col">
        <SkeletonRow icon={false} />
        <SkeletonRow icon={false} />
        <SkeletonRow icon={false} />
      </div>
    )

  const rows = list.data.pages
    .flatMap((p) => p.items)
    .flatMap((t) => t.lines.filter((l) => counts(drill, l.categoryId, categories)).map((line) => ({ t, line })))
  return (
    <div className="flex flex-col divide-y divide-divider border-t border-divider">
      {rows.length === 0 && <p className="py-3 text-body text-text-muted">No transactions</p>}
      {rows.map(({ t, line }) => {
        const details = [
          drill.kind === 'category' ? null : (categories.get(line.categoryId ?? '')?.name ?? 'Uncategorized'),
          shortDay(t.date, today),
          accounts.data.find((a) => a.id === t.accountId)?.label,
          t.lines.length > 1 ? 'Split' : null,
        ]
        return (
          <div key={line.id} className="flex items-center justify-between gap-3 py-2.5">
            <span className="flex min-w-0 flex-col gap-0.5">
              <span className="truncate text-body font-medium">{payees.data.find((p) => p.id === t.payeeId)?.name ?? 'No payee'}</span>
              <span className="truncate text-caption text-text-muted">{details.filter(Boolean).join(' · ')}</span>
            </span>
            <Money amount={line.amount} signed className="text-body font-semibold" />
          </div>
        )
      })}
      {list.hasNextPage && (
        <MoreRows loading={list.isFetchingNextPage} failed={list.isFetchNextPageError} onMore={() => void list.fetchNextPage()} />
      )}
    </div>
  )
}

function counts(drill: Drill, categoryId: string | null, categories: Map<string, Category>) {
  if (drill.kind === 'category') return categoryId === drill.id
  const category = categories.get(categoryId ?? '')
  if (drill.kind === 'income') return category?.kind === 'Income'
  const spending = !category || category.kind === 'Expense'
  return spending && (drill.kind === 'total' || (category?.isFixed ?? false) === (drill.kind === 'fixed'))
}
