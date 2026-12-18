import { useState } from 'react'
import { Skeleton, SkeletonRow } from '../../design/Skeleton'
import { LoadError } from '../../design/LoadError'
import { LIST_CARD } from '../../design/patterns'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useCategories, usePayees, useToday } from '../ledger/useLedger'
import { ProblemLine } from '../transactions/TransactionsPage'
import type { Category, Payee } from '../quick-add/useQuickAddData'
import { InboxDesktop } from './InboxDesktop'
import { InboxPhone } from './InboxPhone'
import { renamed, usableCategories } from './inboxRows'
import { useInbox, useInboxActions, type InboxDuplicate, type InboxItem, type InboxMerge, type InboxResponse, type YourEntry } from './useInbox'

/** Everything a layout needs: the sections with any renames applied, and what each button does */
export type InboxView = {
  today: string
  payees: Payee[]
  /** Categories an item can be given */
  categories: Category[]
  categoryName: (id: string | null) => string | undefined
  needsYou: InboxItem[]
  looksRight: InboxItem[]
  duplicates: InboxDuplicate[]
  /** Waiting imports that may be one of your own entries; shown with the duplicates, first */
  merges: InboxMerge[]
  lastImport: InboxResponse['lastImport']
  total: number
  /** Changes the name an item would be confirmed with; nothing is saved until it is confirmed */
  rename: (id: string, name: string) => void
  /** Picks the category an item would be confirmed with; nothing is saved until it is confirmed */
  choose: (id: string, categoryId: string) => void
  /** Confirms one item with its category, or with the one given */
  confirm: (item: InboxItem, categoryId: string | null) => void
  confirmAll: () => void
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
  const actions = useInboxActions()
  const [names, setNames] = useState<Record<string, string>>({})
  const [picks, setPicks] = useState<Record<string, string>>({})

  const data = inbox.data

  const view = ((): InboxView | null => {
    if (!data || !payees.data || !categories.data) return null
    const usable = usableCategories(categories.data)
    const known = payees.data
    const withName = (item: InboxItem) => renamed(item, names[item.transactionId], known, usable)
    // A category you picked replaces the suggestion, so there is no reason left to show
    const withPick = (item: InboxItem): InboxItem => {
      const named = withName(item)
      const pick = picks[item.transactionId]
      return pick && pick !== named.categoryId ? { ...named, categoryId: pick, reason: 'None' } : named
    }
    const suggested = new Map([...data.needsYou, ...data.looksRight].map((i) => [i.transactionId, withName(i).categoryId]))
    const all = categories.data
    const categoryName = (id: string | null) => all.find((c) => c.id === id)?.name
    const needsYou = data.needsYou.map(withPick)
    const looksRight = data.looksRight.map(withPick)

    const confirm = (item: InboxItem, categoryId: string | null) => {
      const category = categoryId ?? item.categoryId
      if (!category) return
      const message = category === suggested.get(item.transactionId) ? `Confirmed ${item.payeeName}` : `${item.payeeName} · ${categoryName(category)}, saved for next time`
      void actions.confirm([{ transactionId: item.transactionId, payeeName: item.payeeName, categoryId: category }], message)
    }
    const confirmAll = () => {
      const lines = looksRight.flatMap((i) => (i.categoryId ? [{ transactionId: i.transactionId, payeeName: i.payeeName, categoryId: i.categoryId }] : []))
      if (lines.length) void actions.confirm(lines, `Confirmed ${lines.length}`)
    }
    return {
      today,
      payees: known,
      categories: usable,
      categoryName,
      needsYou,
      looksRight,
      duplicates: data.duplicates,
      merges: data.merges,
      lastImport: data.lastImport,
      total: needsYou.length + looksRight.length + data.duplicates.length + data.merges.length,
      rename: (id, name) => setNames((current) => ({ ...current, [id]: name })),
      choose: (id, categoryId) => setPicks((current) => ({ ...current, [id]: categoryId })),
      confirm,
      confirmAll,
      keep: (i) => void actions.keep(i.transactionId, `Kept ${i.payeeName}`),
      remove: (i) => void actions.remove(i.transactionId, `Removed new ${i.payeeName}`),
      merge: (i, entry) => void actions.merge(i.transactionId, entry.transactionId, entry.payeeName ? `Merged into your ${entry.payeeName}` : 'Merged into your transfer'),
      separate: (i) => void actions.separate(i.transactionId, `Kept ${i.payeeName} separate`),
    }
  })()

  const failed = inbox.isError || payees.isError || categories.isError
  const retry = () => {
    void inbox.refetch()
    void payees.refetch()
    void categories.refetch()
  }
  const problem = actions.problem && <ProblemLine problem={actions.problem} onDismiss={actions.dismiss} />

  if (!view) {
    if (failed) return <LoadError className="py-4" busy={inbox.isFetching} onRetry={retry} />
    return <InboxSkeleton desktop={desktop} />
  }
  return desktop ? <InboxDesktop view={view} problem={problem} /> : <InboxPhone view={view} problem={problem} />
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
