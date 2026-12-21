import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { LoadError } from '../../design/LoadError'
import { Money } from '../../design/Money'
import { Skeleton, SkeletonRow } from '../../design/Skeleton'
import { ImportDialog } from '../import/ImportDialog'
import { useAccounts, useToday } from '../ledger/useLedger'
import { AddAccountDialog } from './AddAccountDialog'
import { accountKind, mask, typeIcon, type Account } from './accountTypes'
import { useBalances } from './useAccountData'
import { AccountDetail, BalanceFigure, type Run } from './AccountDetail'

/** Desktop: summary and list beside the chosen account; phone: the list, then one account on its own screen */
export function AccountsPage() {
  const { accountId } = useParams()
  const navigate = useNavigate()
  const today = useToday()
  const accounts = useAccounts()
  const balances = useBalances(today)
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

  return (
    <div className="flex flex-col gap-4 py-3 md:gap-4.5 md:py-0">
      <div className="hidden items-center justify-between md:flex">
        <h1 className="text-title font-semibold">Accounts</h1>
        <div className="flex items-center gap-2">
          <Button variant="secondary" onClick={() => setAdding(true)}>
            + Add account
          </Button>
          <Button onClick={() => setImporting(true)}>Import CSV</Button>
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
          <section className="overflow-hidden rounded-lg border border-border bg-surface md:p-1.5">
            {list.map((a) => (
              <AccountRow key={a.id} account={a} balance={balanceOf(a)} chosen={a.id === shown?.id} />
            ))}
            {list.length === 0 && (
              <p className="px-4 py-4 text-body text-text-muted">No accounts yet. Add your checking account and card to start.</p>
            )}
            <button
              type="button"
              onClick={() => setAdding(true)}
              className="flex h-13 w-full cursor-pointer items-center px-4 text-body font-medium text-accent md:hidden"
            >
              + Add account
            </button>
          </section>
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

function AccountRow({ account: a, balance, chosen }: { account: Account; balance: number | null; chosen: boolean }) {
  return (
    <Link
      to={`/accounts/${a.id}`}
      className={
        'flex min-h-17 items-center gap-3 border-b border-divider px-3.5 py-2.5 text-text no-underline ' +
        'md:min-h-14 md:rounded-md md:border-0 md:px-3 md:py-2 ' +
        (chosen ? 'md:bg-accent-tint' : 'md:hover:bg-surface-hover')
      }
    >
      <CategoryIcon icon={typeIcon(a.type)} />
      <span className="flex min-w-0 flex-1 flex-col gap-0.5">
        <span className="truncate text-body font-medium">
          {a.name} <span className="text-label font-normal text-text-muted">{mask(a)}</span>
        </span>
        <span className="truncate text-caption text-text-muted">{accountKind(a)}</span>
      </span>
      <span className="flex flex-col items-end gap-px">
        <BalanceFigure account={a} balance={balance} className="text-body font-semibold" labelClassName="text-micro" />
      </span>
      <span aria-hidden="true" className="text-title text-chevron md:hidden">
        ›
      </span>
    </Link>
  )
}
