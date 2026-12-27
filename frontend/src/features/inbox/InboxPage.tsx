import { useState } from 'react'
import { Skeleton, SkeletonRow } from '../../design/Skeleton'
import { LoadError } from '../../design/LoadError'
import { LIST_CARD } from '../../design/patterns'
import { useIsDesktop } from '../../design/useIsDesktop'
import { NoAccounts } from '../accounts/NoAccounts'
import type { Account } from '../accounts/accountTypes'
import { useAccounts, useCategories, usePayees, useToday } from '../ledger/useLedger'
import { ProblemLine } from '../transactions/TransactionListParts'
import type { Category, Payee } from '../quick-add/useQuickAddData'
import { BankInbox } from './BankInbox'
import { ReviewCards } from './ReviewCards'
import { InboxDesktop } from './InboxDesktop'
import { InboxPhone } from './InboxPhone'
import { NothingImported } from './InboxParts'
import {
  byDirection,
  canTake,
  choiceOf,
  linkLeads,
  listValue,
  renamed,
  rowLinks,
  sameChoice,
  transferLabel,
  usableCategories,
  withChoice,
  type Choice,
  type RowGroup,
  type RowLink,
} from './inboxRows'
import { useInbox, useInboxActions, type InboxDuplicate, type InboxItem, type InboxMerge, type InboxResponse, type YourEntry } from './useInbox'

/** Everything a layout needs: the sections with any renames applied, and what each button does */
export type InboxView = {
  today: string
  payees: Payee[]
  /** Categories an item can be given */
  categories: Category[]
  categoryName: (id: string | null) => string | undefined
  /** Every account, for the Transfer choices and their names */
  accounts: Account[]
  accountName: (id: string | null) => string | undefined
  needsYou: InboxItem[]
  /** Needs you split by what the server suggested, so a row stays put when you pick for it, then by money out and in */
  needsGroups: RowGroup[]
  looksRight: InboxItem[]
  rightGroups: RowGroup[]
  duplicates: InboxDuplicate[]
  /** Waiting imports that may be one of your own entries; shown with the duplicates, first */
  merges: InboxMerge[]
  lastImport: InboxResponse['lastImport']
  total: number
  /** The line joining a Needs you row to the others of its payee */
  linkOf: (id: string) => RowLink | undefined
  /** The rows a name or choice on this one also goes to: those linked to it or, for a row left out, those of the same payee without a choice of their own */
  matesOf: (item: InboxItem) => InboxItem[]
  /** Whether you took this row off its link */
  isAlone: (id: string) => boolean
  /** Changes the name an item, and the rows linked to it, would be confirmed with; nothing is saved until it is confirmed */
  rename: (item: InboxItem, name: string, mates: InboxItem[]) => void
  /** Picks the category or account an item, and the rows linked to it, would be confirmed with; nothing is saved until it is confirmed */
  choose: (item: InboxItem, choice: Choice, mates: InboxItem[]) => void
  /** Puts a note on one row, never on the rows linked to it; it is saved when the row is confirmed */
  annotate: (item: InboxItem, notes: string) => void
  /** Takes a row off the line and puts its suggested name and category back */
  leaveOut: (id: string) => void
  /** Confirms one item, and the rows linked to it, with its category or account or with the choice given */
  confirm: (item: InboxItem, choice: Choice | null, mates?: InboxItem[]) => void
  /** Confirms each of these that has a category or account */
  confirmAll: (items: InboxItem[]) => void
  /** The ticked rows, in the order shown, to be given a category together */
  ticked: InboxItem[]
  isTicked: (id: string) => boolean
  /** Ticks or unticks a row with the rows linked to it, or every row from the last one ticked to this one */
  tick: (item: InboxItem, on: boolean, range?: boolean) => void
  tickAll: (items: InboxItem[], on: boolean) => void
  /** Picks a category or account for the ticked rows; nothing is saved until they are confirmed */
  chooseTicked: (choice: Choice) => void
  /** Confirms the ticked rows that have a category or account, and unticks them all */
  confirmTicked: () => void
  keep: (item: InboxDuplicate) => void
  remove: (item: InboxDuplicate) => void
  merge: (item: InboxMerge, entry: YourEntry) => void
  separate: (item: InboxMerge) => void
}

/** Imported transactions waiting for review: what needs you, possible duplicates and what looks right */
export function InboxPage() {
  const desktop = useIsDesktop()
  const today = useToday()
  const inbox = useInbox()
  const payees = usePayees()
  const categories = useCategories()
  const accounts = useAccounts()
  const actions = useInboxActions(desktop)
  const [names, setNames] = useState<Record<string, string>>({})
  const [notes, setNotes] = useState<Record<string, string>>({})
  const [picks, setPicks] = useState<Record<string, Choice>>({})
  const [alone, setAlone] = useState<ReadonlySet<string>>(new Set())
  const [ticks, setTicks] = useState<ReadonlySet<string>>(new Set())
  const [lastTicked, setLastTicked] = useState<string | null>(null)

  const data = inbox.data

  const view = ((): InboxView | null => {
    if (!data || !payees.data || !categories.data || !accounts.data) return null
    const usable = usableCategories(categories.data)
    const known = payees.data
    const allAccounts = accounts.data
    const withName = (item: InboxItem) => renamed(item, names[item.transactionId], known, usable, allAccounts)
    // Which group a row is in follows what the server suggested, so a row stays put when you pick for it
    const unfilled = new Set(data.needsYou.filter((i) => !choiceOf(i)).map((i) => i.transactionId))
    // A category or account you picked replaces the suggestion, so there is no reason left to show
    const withPick = (item: InboxItem): InboxItem => {
      const named = { ...withName(item), notes: notes[item.transactionId] ?? item.notes }
      const choice = picks[item.transactionId]
      return choice && !sameChoice(choice, choiceOf(named)) ? withChoice(named, choice) : named
    }
    const suggested = new Map([...data.needsYou, ...data.looksRight].map((i) => [i.transactionId, choiceOf(withName(i))]))
    const all = categories.data
    const categoryName = (id: string | null) => all.find((c) => c.id === id)?.name
    const accountName = (id: string | null) => allAccounts.find((a) => a.id === id)?.label
    const needsYou = data.needsYou.map(withPick)
    const looksRight = data.looksRight.map(withPick)
    const needsGroups = [
      ...byDirection(needsYou.filter((i) => unfilled.has(i.transactionId)), 'Choose category · '),
      ...byDirection(needsYou.filter((i) => !unfilled.has(i.transactionId)), 'Check category · ', true),
    ]
    const rightGroups = byDirection(looksRight)
    // Rows of one payee are linked while they are in the same group, move money the same way and have the same category or account, or none yet
    const payeeKey = (i: InboxItem) => [unfilled.has(i.transactionId), i.amount > 0, i.payeeName.toLowerCase()].join('|')
    const leads = linkLeads(needsYou, (i) => (alone.has(i.transactionId) ? null : `${listValue(i)}|${payeeKey(i)}`))
    const leadOf = (id: string) => leads.get(id)
    const links = new Map(needsGroups.flatMap((g) => [...rowLinks(g.items, leadOf)]))
    const matesOf = ({ transactionId: id }: InboxItem) => {
      const lead = leadOf(id)
      if (lead) return needsYou.filter((i) => i.transactionId !== id && leadOf(i.transactionId) === lead)
      const row = needsYou.find((i) => i.transactionId === id)
      return row ? needsYou.filter((i) => !alone.has(i.transactionId) && !picks[i.transactionId] && payeeKey(i) === payeeKey(row)) : []
    }
    // A change made to one row while others could have followed takes it off the link; one made to several puts it on
    const settle = (item: InboxItem, mates: InboxItem[]) => {
      if (!mates.length && !matesOf(item).length) return
      setAlone((current) => new Set(mates.length ? [...current].filter((id) => id !== item.transactionId) : [...current, item.transactionId]))
    }

    const lineOf = (i: InboxItem, choice: Choice, payeeName = i.payeeName) => ({ transactionId: i.transactionId, payeeName, ...choice, teaches: !alone.has(i.transactionId), notes: i.notes?.trim() || null })

    const confirm = (item: InboxItem, picked: Choice | null, mates: InboxItem[] = []) => {
      const choice = picked ?? choiceOf(item)
      if (!choice) return
      const what = choice.transferAccountId ? transferLabel(item.amount, accountName(choice.transferAccountId)) : categoryName(choice.categoryId)
      const lines = [item, ...mates.filter((m) => canTake(m, choice))].map((i) => lineOf(i, choice, item.payeeName))
      if (lines.length > 1) return void actions.confirm(lines, `Confirmed ${lines.length} ${item.payeeName}`)
      const message = alone.has(item.transactionId) || sameChoice(choice, suggested.get(item.transactionId) ?? null) ? `Confirmed ${item.payeeName}` : `${item.payeeName} · ${what}, saved for next time`
      void actions.confirm(lines, message)
    }
    const choose = (item: InboxItem, choice: Choice, mates: InboxItem[]) => {
      const following = mates.filter((m) => canTake(m, choice))
      settle(item, following)
      const ids = [item, ...following].map((i) => i.transactionId)
      setPicks((current) => ({ ...current, ...Object.fromEntries(ids.map((id) => [id, choice])) }))
      const other = following.filter((m) => m.payeeName !== item.payeeName)
      if (other.length) setNames((current) => ({ ...current, ...Object.fromEntries(other.map((m) => [m.transactionId, item.payeeName])) }))
    }
    const rename = (item: InboxItem, name: string, mates: InboxItem[]) => {
      if (name.trim() === item.payeeName) return
      settle(item, mates)
      setNames((current) => ({ ...current, ...Object.fromEntries([item, ...mates].map((i) => [i.transactionId, name])) }))
    }
    const leaveOut = (id: string) => {
      const without = <T,>(current: Record<string, T>) => Object.fromEntries(Object.entries(current).filter(([key]) => key !== id))
      setPicks(without)
      setNames(without)
      setAlone((current) => new Set([...current, id]))
    }
    const confirmAll = (items: InboxItem[]) => {
      const lines = items.flatMap((i) => {
        const choice = choiceOf(i)
        return choice ? [lineOf(i, choice)] : []
      })
      if (lines.length) void actions.confirm(lines, `Confirmed ${lines.length}`)
    }
    const rows = [...needsGroups, ...rightGroups].flatMap((g) => g.items)
    const ticked = rows.filter((i) => ticks.has(i.transactionId))
    const tickAll = (items: InboxItem[], on: boolean) =>
      setTicks((current) => {
        const next = new Set(current)
        for (const { transactionId: id } of items) if (on) next.add(id)
          else next.delete(id)
        return next
      })
    const tick = (item: InboxItem, on: boolean, range = false) => {
      const [from, to] = [lastTicked, item.transactionId].map((id) => rows.findIndex((i) => i.transactionId === id))
      const between = range && from >= 0 ? rows.slice(Math.min(from, to), Math.max(from, to) + 1) : [item]
      setLastTicked(item.transactionId)
      tickAll(between.flatMap((i) => (leadOf(i.transactionId) ? [i, ...matesOf(i)] : [i])), on)
    }
    const chooseTicked = (choice: Choice) =>
      setPicks((current) => ({ ...current, ...Object.fromEntries(ticked.filter((i) => canTake(i, choice)).map((i) => [i.transactionId, choice])) }))
    return {
      today,
      payees: known,
      categories: usable,
      categoryName,
      accounts: allAccounts,
      accountName,
      needsYou,
      needsGroups,
      looksRight,
      rightGroups,
      duplicates: data.duplicates,
      merges: data.merges,
      lastImport: data.lastImport,
      total: needsYou.length + looksRight.length + data.duplicates.length + data.merges.length,
      linkOf: (id) => links.get(id),
      matesOf,
      isAlone: (id) => alone.has(id),
      rename,
      annotate: (item, text) => setNotes((current) => ({ ...current, [item.transactionId]: text })),
      choose,
      leaveOut,
      confirm,
      confirmAll,
      ticked,
      isTicked: (id) => ticks.has(id),
      tick,
      tickAll,
      chooseTicked,
      confirmTicked: () => {
        confirmAll(ticked)
        setTicks(new Set())
      },
      keep: (i) => void actions.keep(i.transactionId, `Kept ${i.payeeName}`),
      remove: (i) => void actions.remove(i.transactionId, `Removed new ${i.payeeName}`),
      merge: (i, entry) => void actions.merge(i.transactionId, entry.transactionId, entry.payeeName ? `Merged into your ${entry.payeeName}` : 'Merged into your transfer'),
      separate: (i) => void actions.separate(i.transactionId, `Kept ${i.payeeName} separate`),
    }
  })()

  const failed = inbox.isError || payees.isError || categories.isError || accounts.isError
  const retry = () => {
    void inbox.refetch()
    void payees.refetch()
    void categories.refetch()
    void accounts.refetch()
  }
  const problem = actions.problem && <ProblemLine problem={actions.problem} onDismiss={actions.dismiss} />

  if (!view) {
    if (failed) return <LoadError className="py-4" busy={inbox.isFetching} onRetry={retry} />
    return <InboxSkeleton desktop={desktop} />
  }
  if (view.total === 0 && !view.lastImport)
    return (
      <div className="flex flex-col gap-3 py-3 md:gap-4 md:pt-0 md:pb-4">
        <h1 className="hidden min-h-9 items-center text-title font-semibold md:flex">Inbox</h1>
        {problem}
        <ReviewCards />
        {view.accounts.length === 0 ? <NoAccounts text="Nothing to review yet" /> : <NothingImported desktop={desktop} />}
        <BankInbox />
      </div>
    )
  return (
    <>
      {view.ticked.length > 0 && <span hidden data-hold-updates />}
      <ReviewCards />
      {desktop ? <InboxDesktop view={view} problem={problem} /> : <InboxPhone view={view} problem={problem} />}
      <BankInbox />
    </>
  )
}

function InboxSkeleton({ desktop }: { desktop: boolean }) {
  return (
    <div className="flex flex-col gap-3 pb-4 md:gap-4">
      {desktop && <Skeleton className="h-7 w-24" />}
      <Skeleton className="h-3.5 w-24" />
      <div className={LIST_CARD}>
        <SkeletonRow />
        <SkeletonRow />
        <SkeletonRow />
        <SkeletonRow />
      </div>
    </div>
  )
}
