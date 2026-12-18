import { shortDay } from '../../design/dates'
import type { OptionGroup } from '../../design/GroupedList'
import { ICONS, type IconName } from '../../design/icons'
import { payeeNamed, type Category, type Payee } from '../quick-add/useQuickAddData'
import type { InboxItem, YourEntry } from './useInbox'

export const iconOf = (c: Category | undefined): IconName => (c && c.icon in ICONS ? (c.icon as IconName) : 'misc')

/** Categories an item can be given: not archived, merged away or built in */
export const usableCategories = (categories: Category[]) => categories.filter((c) => !c.archived && !c.mergedIntoId && c.role === null)

/**
 * The item as it would be confirmed with a different payee name, which only changes the row until it is confirmed:
 * a name you already have uses that payee and, with no category yet, its usual one; any other name is a new payee
 */
export function renamed(item: InboxItem, name: string | undefined, payees: Payee[], usable: Category[]): InboxItem {
  const typed = name?.trim()
  if (!typed || typed.toLowerCase() === item.payeeName.toLowerCase()) return item
  const known = payeeNamed(payees, typed)
  if (!known) {
    const reason = item.categoryId ? (item.reason === 'FromBank' ? 'FromBank' : 'None') : 'NewPayee'
    return { ...item, payeeId: null, payeeName: typed, newPayee: true, reason }
  }
  const usual = usable.find((c) => c.id === known.defaultCategoryId)
  const base = { ...item, payeeId: known.id, payeeName: known.name, newPayee: false }
  if (item.categoryId) return base
  return usual ? { ...base, categoryId: usual.id, reason: 'UsualForPayee' } : { ...base, reason: 'None' }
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

/** The desktop category list: Spending then Income, and Income first for money in */
export function categoryGroups(usable: Category[], moneyIn: boolean): OptionGroup<string>[] {
  const option = (c: Category) => ({ value: c.id, label: c.name, icon: iconOf(c), income: c.kind === 'Income' })
  const spending = { label: moneyIn ? `${OUT} · ${REFUNDS}` : OUT, options: usable.filter((c) => c.kind === 'Expense').map(option) }
  const income = { label: 'Income', income: true, options: usable.filter((c) => c.kind === 'Income').map(option) }
  return moneyIn ? [income, spending] : [spending, income]
}

/** The phone category grid's groups, in the same order */
export function gridGroups(usable: Category[], moneyIn: boolean) {
  const spending = { label: OUT, hint: moneyIn ? REFUNDS : undefined, categories: usable.filter((c) => c.kind === 'Expense') }
  const income = { label: 'Income', income: true, categories: usable.filter((c) => c.kind === 'Income') }
  return moneyIn ? [income, spending] : [spending, income]
}

/** The transaction a possible duplicate may repeat; one still waiting shows its suggested payee and In Inbox */
export const existingLabel = (have: { payeeName?: string | null; categoryName?: string | null; waiting: boolean }) =>
  have.waiting
    ? [have.payeeName, 'In Inbox'].filter(Boolean).join(' · ')
    : [have.payeeName ?? 'No payee', have.categoryName ?? 'Uncategorized'].join(' · ')

/** What one of your entries is: its payee and category, or Split or Transfer to X */
export const entryLabel = (e: YourEntry) =>
  e.split ? 'Split' : e.transferAccountName ? `Transfer to ${e.transferAccountName}` : [e.payeeName ?? 'No payee', e.categoryName ?? 'Uncategorized'].join(' · ')

/** "Visa", "Visa and Checking" or "Visa, Checking and Savings" */
export function joinNames(names: string[]): string {
  if (names.length < 2) return names[0] ?? ''
  return `${names.slice(0, -1).join(', ')} and ${names[names.length - 1]}`
}

/** "Jan 28 · Visa" */
export const metaText = (date: string, account: string, today: string) => `${shortDay(date, today)} · ${account}`
