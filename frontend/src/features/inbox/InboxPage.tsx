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
import {
  canTake,
  choiceOf,
  renamed,
  rowLinks,
  sameChoice,
  similar,
  transferLabel,
  usableCategories,
  withChoice,
  type Choice,
  type Pick,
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
  /** Needs you split by what the server suggested, so a row stays put when you pick for it */
  noCategory: InboxItem[]
  prefilled: InboxItem[]
  looksRight: InboxItem[]
  duplicates: InboxDuplicate[]
  /** Waiting imports that may be one of your own entries; shown with the duplicates, first */
  merges: InboxMerge[]
  lastImport: InboxResponse['lastImport']
  total: number
  /** The line joining a Needs you row to the others that share its choice */
  linkOf: (id: string) => RowLink | undefined
  /** The rows a choice on this one also goes to: those already linked to it or, before it has a choice, those of the same payee without one */
  matesOf: (item: InboxItem) => InboxItem[]
  /** Whether you chose for this row alone */
  pickedAlone: (id: string) => boolean
  /** Changes the name an item, and the rows following it, would be confirmed with; nothing is saved until it is confirmed */
  rename: (id: string, name: string) => void
  /** Picks the category or account an item, and the rows linked to it, would be confirmed with; nothing is saved until it is confirmed */
  choose: (item: InboxItem, choice: Choice, mates: InboxItem[]) => void
  /** Takes a row off the line and puts its suggestion back */
  leaveOut: (id: string) => void
  /** Confirms one item, and the rows linked to it, with its category or account or with the choice given */
  confirm: (item: InboxItem, choice: Choice | null, mates?: InboxItem[]) => void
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
  const [picks, setPicks] = useState<Record<string, Pick>>({})

  const data = inbox.data

  const view = ((): InboxView | null => {
    if (!data || !payees.data || !categories.data || !accounts.data) return null
    const usable = usableCategories(categories.data)
    const known = payees.data
    const allAccounts = accounts.data
    const withName = (item: InboxItem) => renamed(item, names[item.transactionId], known, usable, allAccounts)
    // Which group a row is in follows what the server suggested, so a row stays put when you pick for it
    const unfilled = new Set(data.needsYou.filter((i) => !choiceOf(i)).map((i) => i.transactionId))
    const prefilledIds = new Set(data.needsYou.filter((i) => choiceOf(i)).map((i) => i.transactionId))
    const sameGroup = (a: string, b: string) => (unfilled.has(a) && unfilled.has(b)) || (prefilledIds.has(a) && prefilledIds.has(b))
    // A row stops following when the row it follows was confirmed, moved to another group or was given a choice of its own
    const pickOf = (id: string): Pick | undefined => {
      const pick = picks[id]
      return pick?.leadId && !(sameGroup(id, pick.leadId) && picks[pick.leadId]?.leadId === pick.leadId) ? undefined : pick
    }
    const leadOf = (id: string) => pickOf(id)?.leadId
    // A category or account you picked replaces the suggestion, so there is no reason left to show
    const withPick = (item: InboxItem): InboxItem => {
      const named = withName(item)
      const pick = pickOf(item.transactionId)
      const choice = pick ? choiceOf(pick) : null
      return choice && !sameChoice(choice, choiceOf(named)) ? withChoice(named, choice) : named
    }
    const suggested = new Map([...data.needsYou, ...data.looksRight].map((i) => [i.transactionId, choiceOf(withName(i))]))
    const all = categories.data
    const categoryName = (id: string | null) => all.find((c) => c.id === id)?.name
    const accountName = (id: string | null) => allAccounts.find((a) => a.id === id)?.name
    const needsYou = data.needsYou.map(withPick)
    const looksRight = data.looksRight.map(withPick)
    const noCategory = needsYou.filter((i) => unfilled.has(i.transactionId))
    const prefilled = needsYou.filter((i) => !unfilled.has(i.transactionId))
    const links = new Map([...rowLinks(noCategory, leadOf), ...rowLinks(prefilled, leadOf)])
    const matesOf = (item: InboxItem) => {
      const id = item.transactionId
      const leadId = leadOf(id)
      if (leadId) return needsYou.filter((i) => i.transactionId !== id && leadOf(i.transactionId) === leadId)
      return needsYou.filter((i) => sameGroup(i.transactionId, id) && !pickOf(i.transactionId) && similar(i, item))
    }

    const confirm = (item: InboxItem, picked: Choice | null, mates: InboxItem[] = []) => {
      const choice = picked ?? choiceOf(item)
      if (!choice) return
      const what = choice.transferAccountId ? transferLabel(item.amount, accountName(choice.transferAccountId)) : categoryName(choice.categoryId)
      const lines = [item, ...mates.filter((m) => canTake(m, choice))].map((i) => ({ transactionId: i.transactionId, payeeName: item.payeeName, ...choice }))
      if (lines.length > 1) return void actions.confirm(lines, `Confirmed ${lines.length} ${item.payeeName}`)
      const message = sameChoice(choice, suggested.get(item.transactionId) ?? null) ? `Confirmed ${item.payeeName}` : `${item.payeeName} · ${what}, saved for next time`
      void actions.confirm(lines, message)
    }
    const choose = (item: InboxItem, choice: Choice, mates: InboxItem[]) => {
      const following = mates.filter((m) => canTake(m, choice))
      const leadId = following.length ? item.transactionId : undefined
      const ids = [item, ...following].map((i) => i.transactionId)
      setPicks((current) => ({ ...current, ...Object.fromEntries(ids.map((id) => [id, { ...choice, leadId }])) }))
      const other = following.filter((m) => m.payeeName !== item.payeeName)
      if (other.length) setNames((current) => ({ ...current, ...Object.fromEntries(other.map((m) => [m.transactionId, item.payeeName])) }))
    }
    // The row you chose on renames the ones following it; a row following another goes its own way with the category it had
    const rename = (id: string, name: string) => {
      const pick = pickOf(id)
      const ids = pick?.leadId === id ? needsYou.map((i) => i.transactionId).filter((other) => leadOf(other) === id) : [id]
      setNames((current) => ({ ...current, ...Object.fromEntries(ids.map((other) => [other, name])) }))
      const shown = needsYou.find((i) => i.transactionId === id)
      if (pick?.leadId && pick.leadId !== id && shown?.payeeName.toLowerCase() !== name.trim().toLowerCase())
        setPicks((current) => ({ ...current, [id]: { ...pick, leadId: undefined } }))
    }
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
      noCategory,
      prefilled,
      looksRight,
      duplicates: data.duplicates,
      merges: data.merges,
      lastImport: data.lastImport,
      total: needsYou.length + looksRight.length + data.duplicates.length + data.merges.length,
      linkOf: (id) => links.get(id),
      matesOf,
      pickedAlone: (id) => {
        const pick = pickOf(id)
        return pick !== undefined && !pick.leadId
      },
      rename,
      choose,
      leaveOut: (id) => setPicks((current) => Object.fromEntries(Object.entries(current).filter(([key]) => key !== id))),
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
