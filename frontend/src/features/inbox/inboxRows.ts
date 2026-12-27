import { shortDay } from '../../design/dates'
import type { OptionGroup } from '../../design/GroupedList'
import { iconOf, type IconName } from '../../design/icons'
import type { PickerOption } from '../../design/Picker'
import { accountKind, mask, typeIcon, type Account } from '../accounts/accountTypes'
import { payeeNamed, type Category, type Payee } from '../quick-add/useQuickAddData'
import type { InboxItem, YourEntry } from './useInbox'

/** What an item is confirmed with: a category or, for a transfer, the other account; exactly one is set */
export type Choice = { categoryId: string | null; transferAccountId: string | null }
export const categoryChoice = (categoryId: string): Choice => ({ categoryId, transferAccountId: null })
export const accountChoice = (transferAccountId: string): Choice => ({ categoryId: null, transferAccountId })
export const choiceOf = (item: Choice): Choice | null => (item.categoryId ? categoryChoice(item.categoryId) : item.transferAccountId ? accountChoice(item.transferAccountId) : null)
export const sameChoice = (a: Choice | null, b: Choice | null) => a?.categoryId === b?.categoryId && a?.transferAccountId === b?.transferAccountId

/** The item with a category or account picked over its suggestion, so there is no reason left to show */
export const withChoice = (item: InboxItem, choice: Choice): InboxItem => ({ ...item, ...choice, reason: 'None' })

/** The row each row follows, itself when it is the first with its key; a row without a key is linked to nothing */
export function linkLeads(rows: InboxItem[], keyOf: (row: InboxItem) => string | null): Map<string, string> {
  const firsts = new Map<string, string>()
  const leads = new Map<string, string>()
  for (const row of rows) {
    const key = keyOf(row)
    if (key === null) continue
    if (!firsts.has(key)) firsts.set(key, row.transactionId)
    leads.set(row.transactionId, firsts.get(key)!)
  }
  return leads
}

/** How a row is drawn on the line joining rows that share a choice; rows between two of them are only passed by it */
export type RowLink = { lead: boolean; follows: boolean; count: number; up: boolean; down: boolean }

/** The line for each row of one group, given the row each one follows */
export function rowLinks(rows: InboxItem[], leadOf: (id: string) => string | undefined): Map<string, RowLink> {
  const links = new Map<string, RowLink>()
  for (const { transactionId: leadId } of rows) {
    const members = rows.flatMap((r, i) => (leadOf(r.transactionId) === leadId ? [i] : []))
    if (members.length < 2) continue
    const [first, last] = [members[0], members[members.length - 1]]
    for (let i = first; i <= last; i++) {
      const id = rows[i].transactionId
      const member = leadOf(id) === leadId
      const passing = links.get(id)
      links.set(id, {
        lead: passing?.lead || id === leadId,
        follows: passing?.follows || (member && id !== leadId),
        count: member ? members.length : (passing?.count ?? 0),
        up: passing?.up || i > first,
        down: passing?.down || i < last,
      })
    }
  }
  return links
}

export type RowGroup = { title: string; items: InboxItem[]; canConfirm: boolean }

/** Rows as a money out and a money in group, leaving out an empty one, so a whole group can be given one transfer account */
export const byDirection = (items: InboxItem[], prefix = '', canConfirm = false): RowGroup[] =>
  [
    { title: `${prefix}Money out`, items: items.filter((i) => i.amount <= 0), canConfirm },
    { title: `${prefix}Money in`, items: items.filter((i) => i.amount > 0), canConfirm },
  ].filter((g) => g.items.length > 0)

/** A transfer can't go to the row's own account */
export const canTake = (item: InboxItem, choice: Choice) => item.accountId !== choice.transferAccountId

/** "To Robinhood" for money out, "From Checking" for money in */
export const transferLabel = (amount: number, accountName: string | undefined) => `${amount < 0 ? 'To' : 'From'} ${accountName ?? ''}`.trimEnd()

/** Points at the other account's name for money going to it, away from it for money coming from it */
export const transferIcon = (amount: number): IconName => (amount < 0 ? 'transferOut' : 'transferIn')

/** Accounts an item can be moved to or from: open ones other than its own */
export const transferTargets = (accounts: Account[], item: InboxItem) => accounts.filter((a) => !a.archived && a.id !== item.accountId)

/** Accounts that can be the other side of every one of the rows, none when some bring money in and others take it out */
export const sharedTargets = (accounts: Account[], items: InboxItem[]) =>
  items.every((i) => i.amount > 0) || items.every((i) => i.amount < 0)
    ? accounts.filter((a) => !a.archived && items.every((i) => i.accountId !== a.id))
    : []

/** An account as a Picker choice */
export const accountOption = (a: Account): PickerOption<string> => ({
  value: a.id,
  label: [a.name, mask(a)].filter(Boolean).join(' '),
  detail: accountKind(a),
  icon: typeIcon(a.type),
})

const ACCOUNT = 'account:'

/** The desktop list's first group: the accounts, whose values read account:<id> to tell them from categories */
export function transferGroup(accounts: Account[], item: InboxItem): OptionGroup<string> {
  const options = transferTargets(accounts, item).map((a) => ({ value: ACCOUNT + a.id, label: a.label, icon: typeIcon(a.type), transfer: true }))
  return { label: item.amount > 0 ? 'Transfer from' : 'Transfer to', options }
}

/** The list's value for an item, and the choice a picked value stands for */
export const listValue = (item: Choice) => (item.transferAccountId ? ACCOUNT + item.transferAccountId : item.categoryId)
export const choiceFor = (value: string): Choice => (value.startsWith(ACCOUNT) ? accountChoice(value.slice(ACCOUNT.length)) : categoryChoice(value))

/** Categories an item can be given: not archived, merged away or built in */
export const usableCategories = (categories: Category[]) => categories.filter((c) => !c.archived && !c.mergedIntoId && c.role === null)

/**
 * The item as it would be confirmed with a different payee name, which only changes the row until it is confirmed:
 * a name you already have uses that payee and, with nothing picked yet, its usual category or transfer account; any other name is a new payee
 */
export function renamed(item: InboxItem, name: string | undefined, payees: Payee[], usable: Category[], accounts: Account[]): InboxItem {
  const typed = name?.trim()
  if (!typed) return item
  // Only the capitals changed: a new payee takes them, one you have is renamed in Settings
  if (typed.toLowerCase() === item.payeeName.toLowerCase()) return item.newPayee ? { ...item, payeeName: typed } : item
  const known = payeeNamed(payees, typed)
  if (!known) {
    const reason = item.categoryId || item.transferAccountId ? (item.reason === 'FromBank' ? 'FromBank' : 'None') : 'NewPayee'
    return { ...item, payeeId: null, payeeName: typed, newPayee: true, reason }
  }
  const usual = usable.find((c) => c.id === known.defaultCategoryId)
  const base = { ...item, payeeId: known.id, payeeName: known.name, newPayee: false }
  if (item.categoryId || item.transferAccountId) return base
  if (usual) return { ...base, categoryId: usual.id, reason: 'UsualForPayee' }
  const account = transferTargets(accounts, item).find((a) => a.id === known.transferAccountId)
  return account ? { ...base, transferAccountId: account.id, reason: 'UsualForPayee' } : { ...base, reason: 'None' }
}

/** Why the category is what it is, in the words the Inbox uses; nothing when there is nothing to say */
export function reasonText(item: InboxItem, categoryName: string | undefined): string {
  switch (item.reason) {
    case 'UsualForPayee':
      return `Usual for ${item.payeeName}`
    case 'FromBank':
      return categoryName ? `${categoryName} from your bank` : ''
    case 'NewPayee':
      return 'New payee'
    default:
      return ''
  }
}

const OUT = 'Spending'
const REFUNDS = 'Refunds and paybacks'
const NEITHER = 'Not spending'

/** The desktop category list: Spending then Income, Income first for money in, and what is neither last */
export function categoryGroups(usable: Category[], moneyIn: boolean): OptionGroup<string>[] {
  const option = (c: Category) => ({ value: c.id, label: c.name, icon: iconOf(c), income: c.kind === 'Income' })
  const spending = { label: moneyIn ? `${OUT} · ${REFUNDS}` : OUT, options: usable.filter((c) => c.kind === 'Expense').map(option) }
  const income = { label: 'Income', income: true, options: usable.filter((c) => c.kind === 'Income').map(option) }
  const neither = { label: NEITHER, options: usable.filter((c) => c.kind === 'Transfer').map(option) }
  return moneyIn ? [income, spending, neither] : [spending, income, neither]
}

/** The phone category grid's groups, in the same order */
export function gridGroups(usable: Category[], moneyIn: boolean, chosen?: string | null) {
  const spending = { label: OUT, hint: moneyIn ? REFUNDS : undefined, categories: usable.filter((c) => c.kind === 'Expense') }
  const income = { label: 'Income', income: true, categories: usable.filter((c) => c.kind === 'Income') }
  const neither = { label: NEITHER, categories: usable.filter((c) => c.kind === 'Transfer') }
  if (moneyIn) return [income, spending, neither]
  // Money out offers income only when the row already has an income category
  return income.categories.some((c) => c.id === chosen) ? [spending, income, neither] : [spending, neither]
}

/** The transaction a possible duplicate may repeat; one still waiting shows its suggested payee and In Inbox */
export const existingLabel = (have: { payeeName?: string | null; categoryName?: string | null; waiting: boolean }) =>
  have.waiting
    ? [have.payeeName, 'In Inbox'].filter(Boolean).join(' · ')
    : [have.payeeName ?? 'No payee', have.categoryName ?? 'Uncategorized'].join(' · ')

/** What one of your entries is: its payee and category, or Split or Transfer to X */
export const entryLabel = (e: YourEntry) =>
  e.split ? 'Split' : e.transferAccountName ? `Transfer ${e.amount > 0 ? 'from' : 'to'} ${e.transferAccountName}` : [e.payeeName ?? 'No payee', e.categoryName ?? 'Uncategorized'].join(' · ')

/** "Visa", "Visa and Checking" or "Visa, Checking and Savings" */
export function joinNames(names: string[]): string {
  if (names.length < 2) return names[0] ?? ''
  return `${names.slice(0, -1).join(', ')} and ${names[names.length - 1]}`
}

/** "Jan 28 · Visa" */
export const metaText = (date: string, account: string, today: string) => `${shortDay(date, today)} · ${account}`
