import { useState } from 'react'
import { Skeleton, SkeletonRow } from '../../design/Skeleton'
import { LoadError } from '../../design/LoadError'
import { LIST_CARD } from '../../design/patterns'
import { useIsDesktop } from '../../design/useIsDesktop'
import type { Account } from '../accounts/accountTypes'
import { useAccounts, useCategories, usePayees, useToday } from '../ledger/useLedger'
import { ProblemLine } from '../transactions/TransactionListParts'
import type { Category, Payee } from '../quick-add/useQuickAddData'
import { InboxDesktop } from './InboxDesktop'
import { InboxPhone } from './InboxPhone'
import { choiceOf, renamed, sameChoice, transferLabel, usableCategories, withChoice, type Choice } from './inboxRows'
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
  /** Needs you split by what the server suggested, so a row stays put when you pick for it */
  noCategory: InboxItem[]
  prefilled: InboxItem[]
  looksRight: InboxItem[]
  duplicates: InboxDuplicate[]
  /** Waiting imports that may be one of your own entries; shown with the duplicates, first */
  merges: InboxMerge[]
  lastImport: InboxResponse['lastImport']
  total: number
  /** Changes the name an item would be confirmed with; nothing is saved until it is confirmed */
  rename: (id: string, name: string) => void
  /** Picks the category or account an item would be confirmed with; nothing is saved until it is confirmed */
  choose: (id: string, choice: Choice) => void
  /** Confirms one item with its category or account, or with the choice given */
  confirm: (item: InboxItem, choice: Choice | null) => void
  /** Confirms each of these that has a category or account */
  confirmAll: (items: InboxItem[]) => void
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
  const actions = useInboxActions()
  const [names, setNames] = useState<Record<string, string>>({})
  const [picks, setPicks] = useState<Record<string, Choice>>({})

  const data = inbox.data

  const view = ((): InboxView | null => {
    if (!data || !payees.data || !categories.data || !accounts.data) return null
    const usable = usableCategories(categories.data)
    const known = payees.data
    const allAccounts = accounts.data
    const withName = (item: InboxItem) => renamed(item, names[item.transactionId], known, usable, allAccounts)
    // A category or account you picked replaces the suggestion, so there is no reason left to show
    const withPick = (item: InboxItem): InboxItem => {
      const named = withName(item)
      const pick = picks[item.transactionId]
      return pick && !sameChoice(pick, choiceOf(named)) ? withChoice(named, pick) : named
    }
    const suggested = new Map([...data.needsYou, ...data.looksRight].map((i) => [i.transactionId, choiceOf(withName(i))]))
    const all = categories.data
    const categoryName = (id: string | null) => all.find((c) => c.id === id)?.name
    const accountName = (id: string | null) => allAccounts.find((a) => a.id === id)?.name
    const needsYou = data.needsYou.map(withPick)
    const looksRight = data.looksRight.map(withPick)

    const confirm = (item: InboxItem, picked: Choice | null) => {
      const choice = picked ?? choiceOf(item)
      if (!choice) return
      const what = choice.transferAccountId ? transferLabel(item.amount, accountName(choice.transferAccountId)) : categoryName(choice.categoryId)
      const message = sameChoice(choice, suggested.get(item.transactionId) ?? null) ? `Confirmed ${item.payeeName}` : `${item.payeeName} · ${what}, saved for next time`
      void actions.confirm([{ transactionId: item.transactionId, payeeName: item.payeeName, ...choice }], message)
    }
    const unfilled = new Set(data.needsYou.filter((i) => !choiceOf(i)).map((i) => i.transactionId))
    const confirmAll = (items: InboxItem[]) => {
      const lines = items.flatMap((i) => {
        const choice = choiceOf(i)
        return choice ? [{ transactionId: i.transactionId, payeeName: i.payeeName, ...choice }] : []
      })
      if (lines.length) void actions.confirm(lines, `Confirmed ${lines.length}`)
    }
    return {
      today,
      payees: known,
      categories: usable,
      categoryName,
      accounts: allAccounts,
      accountName,
      needsYou,
      noCategory: needsYou.filter((i) => unfilled.has(i.transactionId)),
      prefilled: needsYou.filter((i) => !unfilled.has(i.transactionId)),
      looksRight,
      duplicates: data.duplicates,
      merges: data.merges,
      lastImport: data.lastImport,
      total: needsYou.length + looksRight.length + data.duplicates.length + data.merges.length,
      rename: (id, name) => setNames((current) => ({ ...current, [id]: name })),
      choose: (id, choice) => setPicks((current) => ({ ...current, [id]: choice })),
      confirm,
      confirmAll,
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
