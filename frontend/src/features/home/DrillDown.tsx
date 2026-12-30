import { useState } from 'react'
import { Link } from 'react-router'
import { Drawer } from '../../design/Drawer'
import { shortDay } from '../../design/dates'
import { FullScreen } from '../../design/FullScreen'
import { LoadError } from '../../design/LoadError'
import { Money } from '../../design/Money'
import { SkeletonRow } from '../../design/Skeleton'
import { ToastHost } from '../../design/Toast'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useAccounts, usePayees } from '../ledger/useLedger'
import type { Category } from '../quick-add/useQuickAddData'
import { RuleDialog } from '../rules/RuleDialog'
import type { RuleBody } from '../rules/useRules'
import { EditTransaction } from '../transactions/EditTransaction'
import { MoreRows, ProblemLine } from '../transactions/TransactionListParts'
import { canChange, type RowNames } from '../transactions/rowText'
import { useTransactionEdits } from '../transactions/useTransactionEdits'
import type { Transaction } from '../transactions/useTransactions'
import { useDrill, type Drill } from './useHome'

const TITLES = { flexible: 'Flexible spending', fixed: 'Fixed spending', total: 'Total spending', income: 'Income', uncategorized: 'Needs a category', ignored: 'Ignored', transfers: 'Transfers' }

type DrillDownProps = {
  drill: Drill | null
  onClose: () => void
  /** Named as the row that was clicked, where the figure has another name */
  title?: string
  /** The figure that was clicked, as the server worked it out; null where there is only a count */
  amount: number | null
  /** The period, such as "January 2027" */
  subtitle: string
  /** The same figure in Transactions */
  link: string
  from: string
  to: string
  today: string
  categories: Map<string, Category>
}

/** The transactions a figure on Home or Spending adds up, over the page: a drawer on desktop, a screen on the phone; a row opens to be edited */
export function DrillDown({ drill, onClose, title, amount, subtitle, link, today, categories, ...range }: DrillDownProps) {
  const desktop = useIsDesktop()
  const heading = !drill ? '' : drill.kind === 'category' ? (categories.get(drill.id)?.name ?? 'Category') : drill.kind === 'purchases' ? drill.name : (title ?? (drill.kind === 'tag' ? 'Tag' : TITLES[drill.kind]))
  const rows = drill && <Rows drill={drill} {...range} today={today} categories={categories} />

  if (!desktop)
    return (
      <FullScreen open={drill !== null} title={heading} onCancel={onClose} cancelLabel="Back" footer={<ToastHost />}>
        <span className="text-label text-text-muted">{subtitle}</span>
        {amount !== null && <Money amount={amount} className="text-figure font-bold" />}
        <div className="pt-3">{rows}</div>
      </FullScreen>
    )

  return (
    <Drawer
      open={drill !== null}
      onClose={onClose}
      title={heading}
      subtitle={subtitle}
      footer={
        drill && (
          <Link
            to={link}
            className="flex h-10 items-center justify-center rounded-md border border-border-control text-body font-semibold text-accent no-underline hover:bg-surface-hover"
          >
            Open in Transactions
          </Link>
        )
      }
    >
      {drill && (
        <>
          {amount !== null && <Money amount={amount} className="text-figure font-bold" />}
          {rows}
          <ToastHost />
        </>
      )}
    </Drawer>
  )
}

/** One row per line, so a split transaction shows only the part this figure counts */
function Rows({ drill, from, to, today, categories }: { drill: Drill; from: string; to: string; today: string; categories: Map<string, Category> }) {
  const list = useDrill(drill, from, to)
  const accounts = useAccounts()
  const payees = usePayees()
  const edits = useTransactionEdits()
  const [editing, setEditing] = useState<Transaction | null>(null)
  const [ruleFor, setRuleFor] = useState<Partial<RuleBody> | null>(null)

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

  const names: RowNames = { accounts: new Map(accounts.data.map((a) => [a.id, a])), payees: new Map(payees.data.map((p) => [p.id, p])), categories }
  const rows = list.data.pages
    .flatMap((p) => p.items)
    // The figure leaves these out, so its list does too
    .filter((t) => drill.kind === 'ignored' || t.ignored !== 'Everything')
    .flatMap((t) => t.lines.filter((l) => counts(drill, l, categories)).map((line) => ({ t, line })))
  return (
    <div className="flex flex-col divide-y divide-divider border-t border-divider">
      {edits.problem && !editing && <ProblemLine problem={edits.problem} onDismiss={edits.dismiss} />}
      {rows.length === 0 && <p className="py-3 text-body text-text-muted">No transactions</p>}
      {rows.map(({ t, line }) => {
        const between = t.transferGroupId ? [t.accountId, t.transferAccountId].map((id) => names.accounts.get(id ?? '')?.label ?? 'Another account') : null
        // A pair is listed by its outgoing side, so only a lone side coming in reads the other way
        if (between && t.amount > 0) between.reverse()
        const details = [
          between || drill.kind === 'category' ? null : (categories.get(line.categoryId ?? '')?.name ?? 'Uncategorized'),
          shortDay(t.date, today),
          between ? null : names.accounts.get(t.accountId)?.label,
          t.lines.length > 1 ? 'Split' : null,
        ]
        const opens = canChange(t, names)
        return (
          <button
            key={line.id}
            type="button"
            disabled={!opens}
            onClick={() => setEditing(t)}
            className={'flex min-h-14 w-full items-center gap-3 py-2.5 text-left ' + (opens ? 'cursor-pointer hover:bg-surface-hover' : '')}
          >
            <span className="flex min-w-0 flex-1 flex-col gap-0.5">
              <span className="truncate text-body font-medium">{between?.join(' → ') ?? names.payees.get(t.payeeId ?? '')?.name ?? 'No payee'}</span>
              <span className="truncate text-caption text-text-muted">{details.filter(Boolean).join(' · ')}</span>
            </span>
            <Money amount={between ? Math.abs(line.amount) : line.amount} signed={!between} className="text-body font-semibold" />
            {/* Rows that can't open keep the space, so amounts stay lined up */}
            <span aria-hidden="true" className={'text-title text-chevron ' + (opens ? '' : 'invisible')}>
              ›
            </span>
          </button>
        )
      })}
      {list.hasNextPage && (
        <MoreRows loading={list.isFetchingNextPage} failed={list.isFetchNextPageError} onMore={() => void list.fetchNextPage()} />
      )}
      {editing && <EditTransaction key={editing.id} transaction={editing} names={names} edits={edits} onClose={() => setEditing(null)} onAddRule={setRuleFor} />}
      {ruleFor && <RuleDialog initial={ruleFor} onClose={() => setRuleFor(null)} onSaved={() => setEditing(null)} />}
    </div>
  )
}

function counts(drill: Drill, { categoryId, tagIds }: Transaction['lines'][number], categories: Map<string, Category>) {
  if (drill.kind === 'category') return categoryId === drill.id
  if (drill.kind === 'uncategorized') return categoryId === null
  const category = categories.get(categoryId ?? '')
  if (drill.kind === 'income') return category?.kind === 'Income'
  if (drill.kind === 'transfers') return category?.kind === 'Transfer'
  const spending = !category || category.kind === 'Expense'
  if (drill.kind === 'tag') return spending && tagIds.includes(drill.id) && (drill.bills || !category?.isFixed)
  if (drill.kind === 'purchases') return spending && (drill.bills || !category?.isFixed)
  return spending && (drill.kind === 'total' || drill.kind === 'ignored' || (category?.isFixed ?? false) === (drill.kind === 'fixed'))
}
