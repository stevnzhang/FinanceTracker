import { useEffect, useId, useMemo, useRef, useState } from 'react'
import { Button } from '../../design/Button'
import { addDays, dayHeader, entryDate, monthLabel, shortDay } from '../../design/dates'
import { DropSlot } from '../../design/DropSlot'
import { FilterChip, type FilterGroup } from '../../design/FilterChip'
import type { OptionGroup } from '../../design/GroupedList'
import { Icon } from '../../design/Icon'
import { ICONS, type IconName } from '../../design/icons'
import { SettingsLink } from '../../app/AppShell'
import { SearchField } from '../../design/Input'
import { LoadError } from '../../design/LoadError'
import { Money } from '../../design/Money'
import { DAY_HEADER, LIST_CARD } from '../../design/patterns'
import { Skeleton, SkeletonRow } from '../../design/Skeleton'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useAccounts, useCategories, usePayees, useToday } from '../ledger/useLedger'
import { useQuickAdd } from '../quick-add/useQuickAdd'
import { useAccountChoices, type Category } from '../quick-add/useQuickAddData'
import type { RowEditor } from './EditCells'
import { DetailsPanel } from './DetailsPanel'
import { EditTransaction } from './EditTransaction'
import { PhoneFilterBar } from './PhoneFilters'
import { canChange, rowLabel, type RowNames } from './rowText'
import { TransactionListRow, TransactionTableHeader, TransactionTableRow } from './TransactionRow'
import { useRowDrag, type DragDay, type DropTarget, type MoveBody } from './useRowDrag'
import { TYPE_OPTIONS, useFilterChoices, type SetFilters } from './useFilterChoices'
import { useTransactionEdits, type EditProblem } from './useTransactionEdits'
import {
  byDay,
  rowKey,
  useTransactionFilters,
  useTransactionList,
  useTransactionMonths,
  useTransactionTotals,
  type Filters,
  type SortOrder,
  type Transaction,
} from './useTransactions'

/** Today, Yesterday, then the weekday and date */
function dayLabel(day: string, today: string, short: boolean) {
  if (day === today) return 'Today'
  if (day === addDays(today, -1)) return 'Yesterday'
  return dayHeader(day, today, { short })
}

const NEXT_SORT: Record<SortOrder, SortOrder> = { newest: 'high', oldest: 'high', high: 'low', low: 'newest' }

/** The categories an entry can be given, as the desktop Category cell lists them */
function categoryGroups(categories: Category[]): OptionGroup<string>[] {
  const usable = categories.filter((c) => !c.archived && !c.mergedIntoId && c.role === null)
  const option = (c: Category) => ({ value: c.id, label: c.name, icon: iconOf(c), income: c.kind === 'Income' })
  return [
    { label: 'Spending', options: usable.filter((c) => c.kind === 'Expense').map(option) },
    { label: 'Income', income: true, options: usable.filter((c) => c.kind === 'Income').map(option) },
  ]
}

export function TransactionsPage() {
  const desktop = useIsDesktop()
  const today = useToday()
  const quickAdd = useQuickAdd()
  const { filters, sort, set, narrowed } = useTransactionFilters()
  const list = useTransactionList(filters, sort)
  const accounts = useAccounts()
  const categories = useCategories()
  const payees = usePayees()
  const choices = useAccountChoices(today)
  const edits = useTransactionEdits()
  const [editing, setEditing] = useState<Transaction | null>(null)
  const [detailsKey, setDetailsKey] = useState<string | null>(null)

  const names = useMemo<RowNames | null>(
    () =>
      accounts.data && categories.data && payees.data
        ? {
            accounts: new Map(accounts.data.map((a) => [a.id, a])),
            categories: new Map(categories.data.map((c) => [c.id, c])),
            payees: new Map(payees.data.map((p) => [p.id, p])),
          }
        : null,
    [accounts.data, categories.data, payees.data],
  )

  const editor: RowEditor | undefined =
    names && categories.data
      ? {
          edits,
          payees: payees.data ?? [],
          categories: categoryGroups(categories.data),
          entryAccounts: choices.accounts.filter((a) => a.trackedBy === 'Transactions').map(choices.choice),
          transferAccounts: choices.accounts.map(choices.choice),
          accountName: (id) => names.accounts.get(id)?.name ?? 'Another account',
          today,
        }
      : undefined

  const failed = list.isError || accounts.isError || categories.isError || payees.isError
  const retry = () => {
    void list.refetch()
    void accounts.refetch()
    void categories.refetch()
    void payees.refetch()
  }
  const items = list.data?.pages.flatMap((p) => p.items) ?? []
  const amountSort = sort === 'high' ? 'desc' : sort === 'low' ? 'asc' : null
  const accountChosen = filters.account !== null

  const clear = () => set({ month: null, type: null, account: null, category: null })
  const onSearch = (q: string) => set({ q }, true)
  const ready = list.data && names
  const empty =
    narrowed || filters.q.trim() ? (
      <p className="px-3.5 py-10 text-center text-text-muted">No transactions match these filters.</p>
    ) : (
      <div className="flex flex-col items-center gap-2 px-3.5 py-10 text-center text-text-muted">
        No transactions yet: import a CSV or add one
        <Button variant="quiet" size="small" onClick={quickAdd}>
          <Icon name="plus" size={16} />
          Add transaction
        </Button>
      </div>
    )
  const more = list.hasNextPage && (
    <MoreRows loading={list.isFetchingNextPage} failed={list.isFetchNextPageError} onMore={() => void list.fetchNextPage()} />
  )
  const dimmed = list.isPlaceholderData ? 'opacity-60' : ''
  const days: DragDay[] = amountSort ? [] : byDay(items)
  const drag = useRowDrag({
    days,
    bottomInset: desktop ? 0 : parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--spacing-tabbar')) || 0,
    onDrop: (t: Transaction, move: MoveBody, date: string) => {
      const label = names ? rowLabel(t, names) : 'transaction'
      void edits.move(t, move, date === t.date ? `Moved ${label}` : `Moved ${label} to ${entryDate(date, today)}`)
    },
  })
  // The panel follows the row in the list, so it closes when the row is deleted or filtered out
  const detailed = desktop && detailsKey ? items.find((t) => rowKey(t) === detailsKey) : undefined
  const narrow = !!detailed
  const details = (t: Transaction) => ({ open: rowKey(t) === detailsKey, onOpen: (x: Transaction) => setDetailsKey(rowKey(x)) })
  const status = names && drag.dragging && drag.target && !drag.ghost ? keyboardStatus(rowLabel(drag.dragging, names), drag.target, days, names, today) : ''

  if (!desktop) {
    let rows
    if (failed && !list.data) rows = <LoadError className={LIST_CARD + ' px-3.5 py-4'} busy={list.isFetching} onRetry={retry} />
    else if (!ready) rows = <div className={LIST_CARD}><ListSkeleton /></div>
    else if (items.length === 0) rows = <div className={LIST_CARD}>{empty}</div>
    else if (amountSort)
      rows = (
        <div className={LIST_CARD}>
          {items.map((t) => (
            <TransactionListRow key={rowKey(t)} transaction={t} names={names} accountChosen={accountChosen} date={shortDay(t.date, today)} onOpen={setEditing} />
          ))}
        </div>
      )
    else
      rows = days.map((day) => (
        <div key={day.date} data-day={day.date} className="flex flex-col">
          <h2 className={DAY_HEADER}>{dayLabel(day.date, today, true)}</h2>
          <div className={LIST_CARD}>
            {drag.layout(day).map((entry) =>
              entry.kind === 'row' ? (
                <TransactionListRow
                  key={rowKey(entry.t)}
                  transaction={entry.t}
                  names={names}
                  accountChosen={accountChosen}
                  onOpen={setEditing}
                  dragKey={rowKey(entry.t)}
                  press={drag.press(entry.t)}
                  hidden={entry.hidden}
                />
              ) : (
                <DropSlot key="drop" size="list" />
              ),
            )}
          </div>
        </div>
      ))

    return (
      <div className="flex flex-col gap-2.5 pb-4">
        <PhoneHeader filters={filters} onSearch={onSearch} />
        <PhoneFilterBar filters={filters} sort={sort} set={set} today={today} />
        <Summary filters={filters} className="text-caption" />
        {edits.problem && <ProblemLine problem={edits.problem} onDismiss={edits.dismiss} />}
        <section
          ref={drag.listRef}
          aria-label="Transactions"
          aria-busy={list.isFetching}
          className={'flex flex-col gap-1.5 transition-opacity select-none [-webkit-touch-callout:none] ' + dimmed}
        >
          {rows}
          {more && <div className={LIST_CARD}>{more}</div>}
          {ready && !amountSort && items.some((t) => canChange(t, names)) && (
            <p className="pt-1.5 text-center text-caption text-text-muted">Press and hold a row, then drag it to move it, even to another day</p>
          )}
        </section>
        {drag.ghost && names && (
          <div className="pointer-events-none fixed z-10" style={{ top: drag.ghost.top, left: drag.ghost.left, width: drag.ghost.width }}>
            <TransactionListRow transaction={drag.ghost.t} names={names} accountChosen={accountChosen} lifted />
          </div>
        )}
        {editing && names && <EditTransaction key={editing.id} transaction={editing} names={names} edits={edits} onClose={() => setEditing(null)} />}
      </div>
    )
  }

  let body
  if (failed && !list.data) body = <LoadError className="px-5 py-4" busy={list.isFetching} onRetry={retry} />
  else if (!ready) body = <ListSkeleton />
  else if (items.length === 0) body = empty
  else if (amountSort)
    body = (
      <div className="flex flex-col px-2 py-1.5">
        {items.map((t) => (
          <TransactionTableRow
            key={rowKey(t)}
            transaction={t}
            names={names}
            accountChosen={accountChosen}
            date={shortDay(t.date, today)}
            editor={editor}
            details={details(t)}
            narrow={narrow}
          />
        ))}
      </div>
    )
  else
    body = days.map((day) => (
      <div key={day.date} data-day={day.date} className="border-b border-border last:border-0">
        <h2 className={DAY_HEADER}>{dayLabel(day.date, today, false)}</h2>
        <div className="flex flex-col px-2 pb-1.5">
          {drag.layout(day).map((entry) =>
            entry.kind === 'slot' ? (
              <DropSlot key="drop" size="table" />
            ) : entry.kind === 'lifted' ? (
              <TransactionTableRow key="drop" transaction={entry.t} names={names} accountChosen={accountChosen} narrow={narrow} lifted />
            ) : (
              <TransactionTableRow
                key={rowKey(entry.t)}
                transaction={entry.t}
                names={names}
                accountChosen={accountChosen}
                editor={drag.dragging ? undefined : editor}
                details={drag.dragging ? undefined : details(entry.t)}
                narrow={narrow}
                dragKey={rowKey(entry.t)}
                grip={drag.grip(entry.t)}
                hidden={entry.hidden}
              />
            ),
          )}
        </div>
      </div>
    ))

  return (
    <div className="flex flex-col gap-4 pb-4">
      <div className="flex items-center justify-between gap-4">
        <h1 className="text-title font-semibold">Transactions</h1>
        <div className="flex items-center gap-2.5">
          <SearchBox filters={filters} onSearch={onSearch} className="w-75" />
          <Button onClick={quickAdd}>
            <Icon name="plus" size={18} />
            Add transaction
          </Button>
        </div>
      </div>
      <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2">
        <FilterBar filters={filters} today={today} set={set} narrowed={narrowed} onClear={clear} />
        <Summary filters={filters} className="text-label" />
      </div>
      {edits.problem && <ProblemLine problem={edits.problem} onDismiss={edits.dismiss} />}
      <div className="flex items-start gap-4">
        <section
          ref={drag.listRef}
          aria-label="Transactions"
          aria-busy={list.isFetching}
          className={'min-w-0 flex-1 rounded-lg border border-border bg-surface transition-opacity ' + dimmed}
        >
          <TransactionTableHeader amountSort={amountSort} onSortAmount={() => set({ sort: NEXT_SORT[sort] })} narrow={narrow} />
          {body}
          {more}
        </section>
        {detailed && names && (
          <DetailsPanel key={detailsKey} transaction={detailed} names={names} edits={edits} onClose={() => setDetailsKey(null)} />
        )}
      </div>
      <p aria-live="assertive" className="sr-only">
        {status}
      </p>
      {drag.ghost && names && (
        <div className="pointer-events-none fixed z-10" style={{ top: drag.ghost.top, left: drag.ghost.left, width: drag.ghost.width }}>
          <TransactionTableRow transaction={drag.ghost.t} names={names} accountChosen={accountChosen} narrow={narrow} lifted />
        </div>
      )}
    </div>
  )
}

/** Read out while a row is moved from the keyboard: where it would land */
function keyboardStatus(label: string, target: DropTarget, days: DragDay[], names: RowNames, today: string) {
  const day = entryDate(target.date, today)
  const below = days.find((d) => d.date === target.date)?.items.find((t) => rowKey(t) === target.before)
  return below ? `Moving ${label}: before ${rowLabel(below, names)}, ${day}` : `Moving ${label}: end of ${day}`
}

/** Phone: the title with Search and Settings; Search opens a box under it, kept open while it holds a search */
function PhoneHeader({ filters, onSearch }: { filters: Filters; onSearch: (q: string) => void }) {
  const [searching, setSearching] = useState(filters.q !== '')
  const close = () => {
    onSearch('')
    setSearching(false)
  }

  return (
    <>
      <header className="flex h-header items-center justify-between">
        <h1 className="text-title font-semibold">Transactions</h1>
        <div className="flex gap-2">
          <button
            type="button"
            aria-label="Search"
            aria-expanded={searching}
            onClick={() => (searching ? close() : setSearching(true))}
            className={
              'flex size-touch cursor-pointer items-center justify-center rounded-full border ' +
              (searching ? 'border-accent bg-accent-tint text-accent-strong' : 'border-border-control bg-surface text-text-secondary')
            }
          >
            <Icon name="search" size={18} />
          </button>
          <SettingsLink />
        </div>
      </header>
      {searching && (
        <div className="flex items-center gap-1">
          <SearchBox filters={filters} onSearch={onSearch} className="flex-1" autoFocus />
          <Button variant="quiet" onClick={close}>
            Cancel
          </Button>
        </div>
      )}
    </>
  )
}

/** Search waits for a pause in typing before it asks the server; the / key jumps to it */
type SearchBoxProps = { filters: Filters; onSearch: (q: string) => void; className: string; autoFocus?: boolean }

function SearchBox({ filters, onSearch, className, autoFocus }: SearchBoxProps) {
  const [text, setText] = useState(filters.q)
  const id = useId()
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== '/' || e.ctrlKey || e.metaKey || e.altKey) return
      const target = e.target as HTMLElement
      if (target.closest('input, textarea, select, [contenteditable="true"]') || document.querySelector('dialog[open], :popover-open')) return
      const box = document.getElementById(id) as HTMLInputElement | null
      if (!box) return
      e.preventDefault()
      box.focus()
      box.select()
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [id])
  const search = useRef(onSearch)
  useEffect(() => {
    search.current = onSearch
  })
  useEffect(() => {
    if (text === filters.q) return
    const wait = setTimeout(() => search.current(text), 250)
    return () => clearTimeout(wait)
  }, [text, filters.q])

  return (
    <SearchField
      id={id}
      className={className}
      autoFocus={autoFocus}
      aria-label="Search transactions"
      aria-keyshortcuts="/"
      placeholder="Search payee, notes, amount"
      value={text}
      onChange={(e) => setText(e.target.value)}
    />
  )
}

type FilterBarProps = {
  filters: Filters
  today: string
  set: SetFilters
  narrowed: boolean
  onClear: () => void
}

const iconOf = (c: Category): IconName => (c.icon in ICONS ? (c.icon as IconName) : 'misc')

/** Month, Type, Account and Category as chips over the table */
function FilterBar({ filters, today, set, narrowed, onClear }: FilterBarProps) {
  const months = useTransactionMonths(today)
  const choices = useFilterChoices(filters, set)
  const option = (c: Category) => ({ value: c.id, label: c.name, icon: iconOf(c), income: c.kind === 'Income' })
  const categoryGroups: FilterGroup<string>[] = [
    ...(choices.spending.length ? [{ label: 'Spending', options: choices.spending.map(option) }] : []),
    ...(choices.income.length ? [{ label: 'Income', income: true, options: choices.income.map(option) }] : []),
  ]

  return (
    <div className="flex flex-wrap items-center gap-2 text-label">
      <span className="mr-0.5 text-text-muted">Show</span>
      <FilterChip
        label="Month"
        allLabel="All months"
        groups={[{ options: months.map((m) => ({ value: m, label: monthLabel(`${m}-01`) })) }]}
        value={filters.month}
        onChange={(month) => set({ month })}
      />
      <FilterChip label="Type" allLabel="All types" allShort="All" groups={[{ options: TYPE_OPTIONS }]} value={filters.type} onChange={choices.pickType} />
      <FilterChip
        label="Account"
        allLabel="All accounts"
        allShort="All"
        groups={[
          {
            options: choices.accounts.map((a) => ({ value: a.id, label: a.name })),
          },
        ]}
        value={filters.account}
        onChange={(account) => set({ account })}
      />
      <FilterChip
        label="Category"
        allLabel="All categories"
        allShort="All"
        groups={categoryGroups}
        value={filters.type === 'transfers' ? null : filters.category}
        onChange={(category) => set({ category })}
        disabled={filters.type === 'transfers'}
      />
      {narrowed && (
        <Button variant="quiet" size="small" onClick={onClear}>
          Clear
        </Button>
      )}
    </div>
  )
}

/** A save that failed: the reason, Try again when the server couldn't be reached, and Dismiss */
export function ProblemLine({ problem, onDismiss }: { problem: EditProblem; onDismiss: () => void }) {
  return (
    <div role="alert" className="flex flex-wrap items-center gap-x-3 gap-y-1 text-label text-warning">
      <span>Not saved: {problem.message}</span>
      {problem.retry && (
        <Button variant="quiet" size="small" onClick={problem.retry}>
          <Icon name="retry" size={16} />
          Try again
        </Button>
      )}
      <Button variant="quiet" size="small" onClick={onDismiss}>
        Dismiss
      </Button>
    </div>
  )
}

/** "12 transactions · Spent $1,981.90 · Income $6,000.00", added up by the server */
function Summary({ filters, className }: { filters: Filters; className: string }) {
  const totals = useTransactionTotals(filters)
  if (!totals.data) return totals.isError ? null : <Skeleton className="h-3.5 w-64" />
  const { count, spent, income } = totals.data
  return (
    <span className={`text-text-muted ${className}`}>
      {count} {count === 1 ? 'transaction' : 'transactions'} · Spent <Money amount={spent} /> · Income <Money amount={income} />
    </span>
  )
}

/** Loads the next page as the end of the list scrolls into view */
function MoreRows({ loading, failed, onMore }: { loading: boolean; failed: boolean; onMore: () => void }) {
  const ref = useRef<HTMLDivElement>(null)
  const more = useRef(onMore)
  useEffect(() => {
    more.current = onMore
  })
  useEffect(() => {
    const el = ref.current
    if (!el || failed || loading) return
    const watch = new IntersectionObserver((entries) => entries[0]?.isIntersecting && more.current(), { rootMargin: '400px' })
    watch.observe(el)
    return () => watch.disconnect()
  }, [failed, loading])

  if (failed) return <LoadError className="px-3.5 py-4 md:px-5" onRetry={onMore} />
  return <div ref={ref}>{loading && <SkeletonRow />}</div>
}

function ListSkeleton() {
  return (
    <div className="flex flex-col py-2">
      <Skeleton className="mx-3.5 my-2 h-3.5 w-28 md:mx-5" />
      <SkeletonRow />
      <SkeletonRow />
      <SkeletonRow />
      <Skeleton className="mx-3.5 my-2 h-3.5 w-28 md:mx-5" />
      <SkeletonRow />
      <SkeletonRow />
    </div>
  )
}
