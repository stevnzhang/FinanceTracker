import { useMemo, useState } from 'react'
import { Button } from '../../design/Button'
import { addDays, dayHeader, entryDate, shortDay } from '../../design/dates'
import { DropSlot } from '../../design/DropSlot'
import { EmptyCard } from '../../design/EmptyCard'
import type { OptionGroup } from '../../design/GroupedList'
import { Icon } from '../../design/Icon'
import { LoadError } from '../../design/LoadError'
import { DAY_HEADER, LIST_CARD } from '../../design/patterns'
import { useIsDesktop } from '../../design/useIsDesktop'
import { NoAccounts } from '../accounts/NoAccounts'
import { useAccounts, useCategories, usePayees, useToday } from '../ledger/useLedger'
import { useQuickAdd } from '../quick-add/useQuickAdd'
import { useAccountChoices, type Category } from '../quick-add/useQuickAddData'
import type { RowEditor } from './EditCells'
import { DetailsPanel } from './DetailsPanel'
import { EditTransaction } from './EditTransaction'
import { RuleDialog } from '../rules/RuleDialog'
import type { RuleBody } from '../rules/useRules'
import { PhoneFilterBar } from './PhoneFilters'
import { canChange, rowLabel, type RowNames } from './rowText'
import { TransactionListRow, TransactionTableHeader, TransactionTableRow } from './TransactionRow'
import { useRowDrag, type DragDay, type DropTarget, type MoveBody } from './useRowDrag'
import { useTransactionEdits } from './useTransactionEdits'
import {
  byDay,
  fetchShownIds,
  rowKey,
  useTransactionFilters,
  useTransactionList,
  type ReviewStatus,
  type SortOrder,
  type Transaction,
} from './useTransactions'
import { iconOf } from '../../design/icons'
import { FilterBar } from './FilterBar'
import { ReviewBar } from './ReviewBar'
import { ListSkeleton, MoreRows, ProblemLine, Summary } from './TransactionListParts'
import { PhoneHeader, SearchBox } from './TransactionSearch'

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
    { label: 'Not spending', options: usable.filter((c) => c.kind === 'Transfer').map(option) },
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
  const [ruleFor, setRuleFor] = useState<Partial<RuleBody> | null>(null)
  // split counts each Split… from a row, so the panel starts again with the editor open
  const [opened, setOpened] = useState<{ key: string; split: number } | null>(null)
  // Ticks belong to the filters they were made under, so what a bar marks is always what was on screen
  const shownBy = JSON.stringify(filters)
  const [selection, setSelection] = useState<{ under: string; ids: Set<string> }>({ under: '', ids: new Set() })
  const ticked = selection.under === shownBy ? selection.ids : new Set<string>()
  const [marking, setMarking] = useState(false)
  const setTicked = (ids: Iterable<string>) => setSelection({ under: shownBy, ids: new Set(ids) })
  const tickOf = (t: Transaction) => ({
    on: ticked.has(t.id),
    any: ticked.size > 0,
    onChange: (on: boolean) => setTicked(on ? [...ticked, t.id] : [...ticked].filter((id) => id !== t.id)),
  })
  const mark = async (status: ReviewStatus) => {
    setMarking(true)
    const what = { Reviewed: 'reviewed', Unreviewed: 'unreviewed', Skipped: 'skipped' }[status]
    if (await edits.review([...ticked], status, `Marked ${ticked.size.toLocaleString('en-US')} ${what}`)) setTicked([])
    setMarking(false)
  }
  const addTags = async (tagIds: string[]) => {
    setMarking(true)
    if (await edits.addTags([...ticked], tagIds)) setTicked([])
    setMarking(false)
  }
  const detailsKey = opened?.key ?? null
  const openDetails = (t: Transaction, startSplit = false) =>
    setOpened((was) => {
      const key = rowKey(t)
      if (was?.key !== key) return { key, split: startSplit ? 1 : 0 }
      return startSplit ? { key, split: was.split + 1 } : was
    })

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
          accountName: (id) => names.accounts.get(id)?.label ?? 'Another account',
          today,
          openDetails,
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

  const clear = () => set({ month: null, type: null, account: null, category: null, tag: null, review: null })
  const onSearch = (q: string) => set({ q }, true)
  const ready = list.data && names
  const blank = ready && !list.isPlaceholderData && items.length === 0 && !narrowed && !filters.q.trim()
  const empty = <p className="px-3.5 py-10 text-center text-text-muted">No transactions match these filters.</p>
  const more = list.hasNextPage && (
    <MoreRows loading={list.isFetchingNextPage} failed={list.isFetchNextPageError} onMore={() => void list.fetchNextPage()} />
  )
  const dimmed = list.isPlaceholderData ? 'opacity-60' : ''
  const days: DragDay<Transaction>[] = amountSort ? [] : byDay(items)
  const drag = useRowDrag({
    days,
    bottomInset: desktop ? 0 : parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--spacing-tabbar')) || 0,
    onDrop: (t: Transaction, move: MoveBody, date: string) => {
      const label = names ? rowLabel(t, names) : 'transaction'
      void edits.move(t, move, date === t.date ? `Moved ${label}` : `Moved ${label} to ${entryDate(date, today)}`)
    },
  })
  const tickAll = async (on: boolean) => {
    if (!on) return setTicked([])
    const loaded = items.map((t) => t.id)
    // Offline, only the rows loaded so far are ticked, and the bar says how many
    setTicked(list.hasNextPage ? await fetchShownIds(filters).catch(() => loaded) : loaded)
  }
  // The panel follows the row in the list, so it closes when the row is deleted or filtered out
  const detailed = desktop && detailsKey ? items.find((t) => rowKey(t) === detailsKey) : undefined
  const narrow = !!detailed
  const details = (t: Transaction) => ({ open: rowKey(t) === detailsKey, onOpen: (x: Transaction) => openDetails(x) })
  const status = names && drag.dragging && drag.target && !drag.ghost ? keyboardStatus(rowLabel(drag.dragging, names), drag.target, days, names, today) : ''

  if (blank)
    return (
      <div className="flex flex-col gap-3 pb-4 md:gap-4">
        {desktop ? (
          <h1 className="flex min-h-9 items-center text-title font-semibold">Transactions</h1>
        ) : (
          <PhoneHeader filters={filters} onSearch={onSearch} blank />
        )}
        {edits.problem && <ProblemLine problem={edits.problem} onDismiss={edits.dismiss} />}
        {accounts.data?.length === 0 ? (
          <NoAccounts text="No transactions yet" />
        ) : (
          <EmptyCard text="No transactions yet">
            <Button onClick={quickAdd}>
              <Icon name="plus" size={18} />
              Add transaction
            </Button>
          </EmptyCard>
        )}
      </div>
    )

  // A phone editor left open behind the form still holds the old values, so saving a rule closes it
  const ruleForm = ruleFor && <RuleDialog initial={ruleFor} onClose={() => setRuleFor(null)} onSaved={() => setEditing(null)} />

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
        {editing && names && <EditTransaction key={editing.id} transaction={editing} names={names} edits={edits} onClose={() => setEditing(null)} onAddRule={setRuleFor} />}
        {ruleForm}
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
            tick={tickOf(t)}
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
                tick={drag.dragging ? undefined : tickOf(entry.t)}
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
          <TransactionTableHeader amountSort={amountSort} onSortAmount={() => set({ sort: NEXT_SORT[sort] })} narrow={narrow} tickAll={items.length ? { on: items.every((t) => ticked.has(t.id)), onChange: tickAll } : undefined} />
          {body}
          {more}
        </section>
        {detailed && names && (
          <DetailsPanel
            key={`${detailsKey}:${opened?.split}`}
            transaction={detailed}
            startSplit={!!opened?.split}
            names={names}
            edits={edits}
            onClose={() => setOpened(null)}
            onAddRule={setRuleFor}
          />
        )}
      </div>
      {ruleForm}
      {ticked.size > 0 && <ReviewBar count={ticked.size} busy={marking} onMark={(status) => void mark(status)} onAddTags={(tagIds) => void addTags(tagIds)} onClear={() => setTicked([])} />}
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
function keyboardStatus(label: string, target: DropTarget, days: DragDay<Transaction>[], names: RowNames, today: string) {
  const day = entryDate(target.date, today)
  const below = days.find((d) => d.date === target.date)?.items.find((t) => rowKey(t) === target.before)
  return below ? `Moving ${label}: before ${rowLabel(below, names)}, ${day}` : `Moving ${label}: end of ${day}`
}
