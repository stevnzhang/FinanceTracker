import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import type { components } from '../../api/schema'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { Checkbox } from '../../design/Checkbox'
import { shortDay, todayIn } from '../../design/dates'
import { LoadError } from '../../design/LoadError'
import { Money } from '../../design/Money'
import { SETTINGS_ROW } from '../../design/patterns'
import { Skeleton, SkeletonRow } from '../../design/Skeleton'
import { Tabs } from '../../design/Tabs'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useToast } from '../../design/useToast'
import { ImportDialog } from '../import/ImportDialog'
import { useAccountImports, useImportActions, useImportFormats } from '../import/useImport'
import { useAccounts, useCategories, usePayees, useTimeZone, useToday } from '../ledger/useLedger'
import { AdjustRow, DesktopDetailRows, PhoneDetailsRow, StartFixRow } from './AccountEditing'
import { AddAccountDialog } from './AddAccountDialog'
import { accountKind, mask, typeIcon, type Account } from './accountTypes'
import { useAccountActions, useBalances, useRecentTransactions } from './useAccountData'

type Transaction = components['schemas']['TransactionResponse']
/** Runs an account change, showing what went wrong if the server refuses it */
type Run = (change: () => Promise<void>) => Promise<boolean>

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

/** What a card owes is shown as a positive "You owe"; balance-tracked accounts have no balance yet */
function BalanceFigure(props: { account: Account; balance: number | null; className: string; labelClassName: string }) {
  const { account, balance, className, labelClassName } = props
  const owes = account.class === 'Liability'
  return (
    <>
      <span className={`${labelClassName} text-text-muted`}>{owes ? 'You owe' : 'Balance'}</span>
      {balance === null ? (
        <span className="text-caption text-text-muted">Not tracked yet</span>
      ) : (
        <Money amount={owes ? -balance : balance} className={className} />
      )}
    </>
  )
}

type DetailProps = { account: Account; balance: number | null; accounts: Account[]; run: Run }

function AccountDetail({ account: a, balance, accounts, run }: DetailProps) {
  const [tab, setTab] = useState<'activity' | 'imports' | 'settings'>('activity')

  return (
    <section
      aria-label="Account details"
      className="flex flex-col gap-4 md:gap-5 md:rounded-lg md:border md:border-border md:bg-surface md:p-6"
    >
      <Link to="/accounts" className="flex h-header items-center text-body font-medium text-accent no-underline md:hidden">
        ‹ Accounts
      </Link>
      <div className="flex items-center gap-3 md:gap-3.5">
        <CategoryIcon icon={typeIcon(a.type)} size="grid" />
        <div className="flex min-w-0 flex-col gap-0.5">
          <h2 className="truncate text-title font-semibold">
            {a.name} <span className="text-body font-normal text-text-muted">{mask(a)}</span>
          </h2>
          <span className="text-label text-text-muted">{accountKind(a)}</span>
        </div>
      </div>
      <div className="flex flex-col gap-0.5">
        <BalanceFigure account={a} balance={balance} className="text-figure font-bold" labelClassName="text-label" />
      </div>
      <div className="flex flex-col gap-4 md:gap-2">
        <Tabs
          label="Account"
          tabs={[
            {
              value: 'activity',
              label: (
                <>
                  <span className="md:hidden">Activity</span>
                  <span className="hidden md:inline">Recent activity</span>
                </>
              ),
            },
            { value: 'imports', label: 'Imports' },
            { value: 'settings', label: 'Settings' },
          ]}
          value={tab}
          onChange={setTab}
        />
        <div className="overflow-hidden rounded-lg border border-border bg-surface md:overflow-visible md:rounded-none md:border-0">
          {tab === 'activity' ? (
            <RecentActivity account={a} accounts={accounts} />
          ) : tab === 'imports' ? (
            <AccountImports account={a} run={run} />
          ) : (
            <AccountSettings account={a} balance={balance} run={run} />
          )}
        </div>
      </div>
    </section>
  )
}

function RecentActivity({ account: a, accounts }: { account: Account; accounts: Account[] }) {
  const today = useToday()
  const recent = useRecentTransactions(a.id, today)
  const payees = usePayees()
  const categories = useCategories()

  if (a.trackedBy === 'Balance')
    return <p className="px-3.5 py-4 text-body text-text-muted md:px-0">{a.name} is tracked by its balance, which comes later.</p>
  if (recent.isError || payees.isError || categories.isError)
    return (
      <LoadError
        className="px-3.5 py-4 md:px-0"
        busy={recent.isFetching || payees.isFetching || categories.isFetching}
        onRetry={() => {
          void recent.refetch()
          void payees.refetch()
          void categories.refetch()
        }}
      />
    )
  // Labels need the payee and category names, so wait for all three
  if (!recent.data || !payees.data || !categories.data)
    return (
      <div className="flex flex-col md:-mx-3">
        <SkeletonRow icon={false} />
        <SkeletonRow icon={false} />
        <SkeletonRow icon={false} />
      </div>
    )

  const name = (list: { id: string; name: string }[] | undefined, id: string | null | undefined) =>
    list?.find((x) => x.id === id)?.name
  const label = (t: Transaction) => {
    if (t.transferAccountId) {
      const other = name(accounts, t.transferAccountId) ?? 'another account'
      return t.amount < 0 ? `Transfer → ${other}` : `Transfer from ${other}`
    }
    return name(payees.data, t.payeeId) ?? name(categories.data, t.lines[0]?.categoryId) ?? t.notes ?? 'Uncategorized'
  }

  return (
    <div className="flex flex-col">
      {recent.data.length === 0 && <p className="px-3.5 py-4 text-body text-text-muted md:px-0">No activity in the last 90 days.</p>}
      {recent.data.map((t) => (
        <div key={t.id} className="flex min-h-13 items-center gap-3 border-b border-divider px-3.5 md:min-h-11.5 md:px-0">
          <span className="hidden w-15 shrink-0 text-text-muted md:block">{shortDay(t.date, today)}</span>
          <span className="flex min-w-0 flex-1 flex-col gap-px">
            <span className="truncate">{label(t)}</span>
            <span className="text-caption text-text-muted md:hidden">{shortDay(t.date, today)}</span>
          </span>
          <Money amount={t.amount} signed transfer={t.transferAccountId !== null} className="font-semibold" />
        </div>
      ))}
      <Link
        to={`/transactions?account=${a.id}`}
        className="flex h-12.5 items-center justify-between px-3.5 font-medium text-accent no-underline md:mt-3 md:h-auto md:justify-start md:gap-1 md:px-0"
      >
        All {a.name} transactions
        <span aria-hidden="true" className="text-title md:hidden">
          ›
        </span>
        <span aria-hidden="true" className="hidden md:inline">
          →
        </span>
      </Link>
    </div>
  )
}

/** The account's imported files, newest first, each with Undo import */
function AccountImports({ account: a, run }: { account: Account; run: Run }) {
  const imports = useAccountImports(a.id)
  const actions = useImportActions()
  const toast = useToast()
  const timeZone = useTimeZone()
  const today = useToday()

  if (imports.isError)
    return <LoadError className="px-3.5 py-4 md:px-0" busy={imports.isFetching} onRetry={() => void imports.refetch()} />
  if (!imports.data)
    return (
      <div className="flex flex-col md:-mx-3">
        <SkeletonRow icon={false} />
        <SkeletonRow icon={false} />
      </div>
    )
  if (imports.data.length === 0) return <p className="px-3.5 py-4 text-body text-text-muted md:px-0">No imports yet</p>

  const undo = async (id: string, fileName: string) => {
    if (await run(() => actions.undo(id))) toast(`Undid import of ${fileName}`, () => void run(() => actions.restore(id)))
  }

  return (
    <div className="flex flex-col">
      {imports.data.map((b) => (
        <div key={b.id} className="flex min-h-15 items-center justify-between gap-3 border-b border-divider px-3.5 last:border-0 md:min-h-13 md:px-0">
          <span className="flex min-w-0 flex-col gap-px">
            <span className="truncate">{b.fileName}</span>
            <span className="text-caption text-text-muted">
              {shortDay(todayIn(timeZone, new Date(b.importedAt)), today)} · {b.added} {b.added === 1 ? 'transaction' : 'transactions'}
            </span>
          </span>
          <Button variant="warning" size="small" className="shrink-0" onClick={() => void undo(b.id, b.fileName)}>
            Undo import
          </Button>
        </div>
      ))}
    </div>
  )
}

function AccountSettings({ account: a, balance, run }: { account: Account; balance: number | null; run: Run }) {
  const actions = useAccountActions()
  const importActions = useImportActions()
  const formats = useImportFormats()
  const toast = useToast()
  const navigate = useNavigate()
  const desktop = useIsDesktop()

  const saved = formats.data?.some((f) => f.accountId === a.id) ?? false
  const forget = async () => {
    if (await run(() => importActions.forgetFormat(a.id)))
      toast(`Forgot ${a.name} columns`, () => void run(() => importActions.restoreFormat(a.id)))
  }

  const setSaving = async (on: boolean) => {
    if (await run(() => actions.update(a, { countsAsSaving: on })))
      toast(on ? `${a.name} counts as saving` : `${a.name} no longer counts as saving`, () => void run(() => actions.update(a, {})))
  }
  const archive = async () => {
    if (await run(() => actions.archive(a.id))) toast(`Archived ${a.name}`, () => void run(() => actions.restore(a.id)))
  }
  const restore = async () => {
    if (await run(() => actions.restore(a.id))) toast(`Restored ${a.name}`, () => void run(() => actions.archive(a.id)))
  }
  const remove = async () => {
    if (!(await run(() => actions.remove(a.id)))) return
    navigate('/accounts')
    // A deleted id can't be reused, so Undo adds the same account again under a new one
    const { name, type, class: accountClass, institution, currency, countsAsSaving, manualOnly, trackedBy, openingBalance, openingDate, lastFour } = a
    const again = { id: crypto.randomUUID(), name, type, class: accountClass, institution, currency, countsAsSaving, manualOnly, trackedBy, openingBalance, openingDate, lastFour }
    toast(`Deleted ${a.name}`, () => void run(() => actions.create(again)))
  }

  return (
    <div className="flex flex-col">
      {desktop ? <DesktopDetailRows account={a} run={run} /> : <PhoneDetailsRow account={a} run={run} />}
      <StartFixRow account={a} run={run} />
      {balance !== null && <AdjustRow account={a} balance={balance} run={run} desktop={desktop} />}
      <label className={SETTINGS_ROW + ' cursor-pointer'}>
        <span className="text-text-muted">Counts as saving</span>
        <Checkbox checked={a.countsAsSaving} onChange={(on) => void setSaving(on)} />
      </label>
      <div className={SETTINGS_ROW}>
        <span className="text-text-muted">CSV format</span>
        <span className="flex items-center gap-3">
          {formats.data && <span>{saved ? 'Saved' : 'Not set up yet'}</span>}
          {saved && desktop && (
            <Button variant="secondary" size="small" onClick={() => void forget()}>
              Forget
            </Button>
          )}
        </span>
      </div>
      <div className={SETTINGS_ROW}>
        <span className="text-text-muted">{a.archived ? 'Archived' : 'Archive account'}</span>
        {a.archived ? (
          <Button variant="secondary" size="small" onClick={() => void restore()}>
            Restore
          </Button>
        ) : (balance ?? 0) === 0 ? (
          <Button variant="warning" size="small" onClick={() => void archive()}>
            Archive
          </Button>
        ) : (
          <span className="text-label text-text-muted">Only at a $0 balance</span>
        )}
      </div>
      {!a.hasHistory && (
        <div className={SETTINGS_ROW}>
          <span className="flex flex-col gap-0.5">
            <span className="text-text-muted">Delete account</span>
            <span className="text-caption text-text-muted">Only while it has no transactions</span>
          </span>
          <Button variant="danger" size="small" onClick={() => void remove()}>
            Delete
          </Button>
        </div>
      )}
    </div>
  )
}
