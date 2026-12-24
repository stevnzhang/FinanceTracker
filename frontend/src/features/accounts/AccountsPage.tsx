import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { DropSlot } from '../../design/DropSlot'
import { Icon } from '../../design/Icon'
import { LoadError } from '../../design/LoadError'
import { Money } from '../../design/Money'
import { Skeleton, SkeletonRow } from '../../design/Skeleton'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useToast } from '../../design/useToast'
import { ImportDialog } from '../import/ImportDialog'
import { useAccounts, useToday } from '../ledger/useLedger'
import type { GripHandlers, PressHandlers } from '../transactions/TransactionRow'
import { useRowDrag } from '../transactions/useRowDrag'
import { AddAccountDialog } from './AddAccountDialog'
import { accountKind, mask, typeIcon, type Account } from './accountTypes'
import { NoAccounts } from './NoAccounts'
import { useAccountActions, useBalances } from './useAccountData'
import { AccountDetail, BalanceFigure, type Run } from './AccountDetail'

// The accounts are one list to drag within, which the shared drag code calls a day
const LIST = 'accounts'

/** Desktop: summary and list beside the chosen account; phone: the list, then one account on its own screen */
export function AccountsPage() {
  const { accountId } = useParams()
  const navigate = useNavigate()
  const today = useToday()
  const accounts = useAccounts()
  const balances = useBalances(today)
  const desktop = useIsDesktop()
  const actions = useAccountActions()
  const toast = useToast()
  const [adding, setAdding] = useState(false)
  const [importing, setImporting] = useState(false)
  const [problem, setProblem] = useState<string | null>(null)

  const list = [...(accounts.data ?? [])].sort((a, b) => Number(a.archived) - Number(b.archived))
  const selected = list.find((a) => a.id === accountId)
  const shown = selected ?? list[0]
  const balanceOf = (a: Account) =>
    a.trackedBy === 'Balance' ? null : (balances.data?.accounts.find((b) => b.accountId === a.id)?.balance ?? 0)

  const run: Run = async (change) => {
    setProblem(null)
    try {
      await change()
      return true
    } catch (error) {
      setProblem((error as Error).message)
      return false
    }
  }

  const open = list.filter((a) => !a.archived)
  const day = { date: LIST, items: open.map((a) => ({ ...a, date: LIST })) }
  const drag = useRowDrag({
    days: [day],
    bottomInset: desktop ? 0 : parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--spacing-tabbar')) || 0,
    onDrop: (a, { beforeId }) => {
      const before = open.map((x) => x.id)
      const ids = before.filter((id) => id !== a.id)
      ids.splice(beforeId ? ids.indexOf(beforeId) : ids.length, 0, a.id)
      void run(() => actions.reorder(ids)).then((saved) => {
        if (saved) toast(`Moved ${a.label}`, () => actions.reorder(before))
      })
    },
  })
  const movable = open.length > 1
  const below = open.find((a) => a.id === drag.target?.before)
  const status = drag.dragging && !drag.ghost ? `Moving ${drag.dragging.label}: ${below ? `before ${below.label}` : 'last'}` : ''

  if (accounts.isError || balances.isError)
    return (
      <LoadError
        className="py-3"
        busy={accounts.isFetching || balances.isFetching}
        onRetry={() => {
          void accounts.refetch()
          void balances.refetch()
        }}
      />
    )
  if (!accounts.data || !balances.data) return <AccountsSkeleton />

  if (list.length === 0)
    return (
      <div className="flex flex-col gap-4 py-3 md:gap-4.5 md:py-0">
        <h1 className="hidden min-h-9 items-center text-title font-semibold md:flex">Accounts</h1>
        <NoAccounts text="No accounts yet" onAdded={(id) => navigate(`/accounts/${id}`)} />
      </div>
    )

  return (
    <div className="flex flex-col gap-4 py-3 md:gap-4.5 md:py-0">
      <div className="hidden items-center justify-between md:flex">
        <h1 className="text-title font-semibold">Accounts</h1>
        <div className="flex items-center gap-2">
          <Button variant="secondary" onClick={() => setImporting(true)}>
            Import CSV
          </Button>
          <Button onClick={() => setAdding(true)}>
            <Icon name="plus" size={18} />
            Add account
          </Button>
        </div>
      </div>
      {problem && (
        <p role="alert" className="text-label text-warning">
          {problem}
        </p>
      )}

      <div className="flex flex-col gap-5 md:flex-row md:items-start">
        <div className={(selected ? 'hidden md:flex' : 'flex') + ' flex-col gap-3.5 md:w-list-pane md:shrink-0'}>
          <Summary totals={balances.data} />
          <section ref={drag.listRef} className="overflow-hidden rounded-lg border border-border bg-surface md:p-1.5">
            <div data-day={LIST}>
              {drag.layout(day).map((entry) =>
                entry.kind === 'slot' ? (
                  <DropSlot key="drop" size={desktop ? 'table' : 'list'} />
                ) : (
                  <AccountRow
                    key={entry.t.id}
                    account={entry.t}
                    balance={balanceOf(entry.t)}
                    chosen={entry.t.id === shown?.id}
                    grip={movable && desktop ? drag.grip(entry.t) : undefined}
                    press={movable && !desktop ? drag.press(entry.t) : undefined}
                    lifted={entry.kind === 'lifted'}
                    hidden={entry.kind === 'row' && entry.hidden}
                  />
                ),
              )}
            </div>
            {list
              .filter((a) => a.archived)
              .map((a) => (
                <AccountRow key={a.id} account={a} balance={balanceOf(a)} chosen={a.id === shown?.id} />
              ))}
            <button
              type="button"
              onClick={() => setAdding(true)}
              className="flex h-13 w-full cursor-pointer items-center gap-2 px-4 text-body font-medium text-accent md:hidden"
            >
              <Icon name="plus" size={18} />
              Add account
            </button>
          </section>
          {movable && <p className="text-center text-caption text-text-muted md:hidden">Press and hold an account, then drag it to move it</p>}
          <p role="status" className="sr-only">
            {status}
          </p>
          {drag.ghost && (
            <div className="pointer-events-none fixed z-10" style={{ top: drag.ghost.top, left: drag.ghost.left, width: drag.ghost.width }}>
              <AccountRow account={drag.ghost.t} balance={balanceOf(drag.ghost.t)} chosen={false} lifted />
            </div>
          )}
        </div>

        {shown && (
          <div className={(selected ? 'flex' : 'hidden md:flex') + ' min-w-0 flex-1 flex-col'}>
            <AccountDetail key={shown.id} account={shown} balance={balanceOf(shown)} accounts={list} run={run} />
          </div>
        )}
      </div>

      <AddAccountDialog open={adding} onClose={() => setAdding(false)} onAdded={(id) => navigate(`/accounts/${id}`)} />
      {importing && <ImportDialog onClose={() => setImporting(false)} />}
    </div>
  )
}

/** The page's layout in grey while accounts and balances load */
function AccountsSkeleton() {
  return (
    <div className="flex flex-col gap-4 py-3 md:gap-4.5 md:py-0">
      <Skeleton className="hidden h-8 w-36 md:block" />
      <div className="flex flex-col gap-5 md:flex-row md:items-start">
        <div className="flex flex-col gap-3.5 md:w-list-pane md:shrink-0">
          <div className="flex flex-col gap-3 rounded-lg border border-border bg-surface p-4.5 md:px-5">
            <Skeleton className="h-3.5 w-36" />
            <Skeleton className="h-9 w-44" />
            <Skeleton className="h-3.5 w-full" />
          </div>
          <div className="rounded-lg border border-border bg-surface md:p-1.5">
            <SkeletonRow />
            <SkeletonRow />
            <SkeletonRow />
          </div>
        </div>
        <div className="hidden min-w-0 flex-1 flex-col gap-5 rounded-lg border border-border bg-surface p-6 md:flex">
          <span className="flex items-center gap-3.5">
            <Skeleton className="size-icon-grid rounded-full" />
            <Skeleton className="h-6 w-40" />
          </span>
          <Skeleton className="h-9 w-48" />
          <Skeleton className="h-4 w-full" />
          <Skeleton className="h-4 w-full" />
        </div>
      </div>
    </div>
  )
}

/** The three totals come from the server */
function Summary({ totals }: { totals: { balance: number; owed: number; netWorth: number } }) {
  const item = (label: string, amount: number) => (
    <div className="flex flex-col gap-0.5 md:flex-row md:justify-between">
      <span className="text-caption text-text-muted md:text-label">{label}</span>
      <Money amount={amount} className="text-body font-semibold md:text-label" />
    </div>
  )

  return (
    <section className="flex flex-col gap-3 rounded-lg border border-border bg-surface p-4.5 md:gap-2.5 md:px-5">
      <div className="flex flex-col gap-1 md:gap-2.5">
        <span className="text-label font-medium text-text-muted">After paying your card</span>
        <Money amount={totals.netWorth} className="text-figure leading-none font-bold" />
      </div>
      <div className="grid grid-cols-2 gap-3 border-t border-divider pt-3 md:grid-cols-1 md:gap-2.5 md:pt-2.5">
        {item('Balance', totals.balance)}
        {item('Owed on cards', totals.owed)}
      </div>
    </section>
  )
}

type AccountRowProps = {
  account: Account
  balance: number | null
  chosen: boolean
  /** How it is picked up to be moved: by its handle on desktop, by pressing and holding on phone */
  grip?: GripHandlers
  press?: PressHandlers
  lifted?: boolean
  hidden?: boolean
}

function AccountRow({ account: a, balance, chosen, grip, press, lifted, hidden }: AccountRowProps) {
  return (
    <div
      data-row={hidden ? undefined : a.id}
      data-lifted={lifted || undefined}
      {...press}
      className={
        (hidden ? 'hidden' : 'flex') +
        ' group min-h-17 items-center md:min-h-14 md:rounded-md ' +
        (lifted ? 'rounded-lg border border-border-control bg-surface shadow-lifted ' : 'border-b border-divider md:border-0 ') +
        (chosen && !lifted ? 'md:bg-accent-tint' : 'md:hover:bg-surface-hover') +
        (press ? ' select-none [-webkit-touch-callout:none]' : '')
      }
    >
      {grip && !lifted ? (
        <button
          type="button"
          data-grip
          aria-label={`Move ${a.label}`}
          data-tooltip="Drag to move, or press Space"
          {...grip}
          className="flex h-8 w-6 shrink-0 cursor-grab touch-none items-center justify-center rounded-sm text-text-faint opacity-0 group-hover:opacity-100 hover:text-text-muted focus-visible:opacity-100"
        >
          <Icon name="grip" size={16} />
        </button>
      ) : (
        <span className="hidden w-6 shrink-0 justify-center text-text-muted md:flex">{lifted && <Icon name="grip" size={16} />}</span>
      )}
      <Link
        to={`/accounts/${a.id}`}
        draggable={false}
        className="flex min-w-0 flex-1 items-center gap-3 self-stretch px-3.5 py-2.5 text-text no-underline md:py-2 md:pr-3 md:pl-0"
      >
        <CategoryIcon icon={typeIcon(a.type)} />
        <span className="flex min-w-0 flex-1 flex-col gap-0.5">
          <span className="truncate text-body font-medium">
            {a.name} <span className="text-label font-normal text-text-muted">{mask(a)}</span>
          </span>
          {accountKind(a) && <span className="truncate text-caption text-text-muted">{accountKind(a)}</span>}
        </span>
        <span className="flex flex-col items-end gap-px">
          <BalanceFigure account={a} balance={balance} className="text-body font-semibold" labelClassName="text-micro" />
        </span>
        <span aria-hidden="true" className="text-title text-chevron md:hidden">
          ›
        </span>
      </Link>
    </div>
  )
}
