import type { Category } from '../quick-add/useQuickAddData'
import { useAccounts, useCategories } from '../ledger/useLedger'
import { useTags } from '../tags/useTags'
import type { Filters, ReviewFilter, TypeFilter, useTransactionFilters } from './useTransactions'

/** Whether a category can hold transactions of this type */
const fitsType = (c: Category, type: TypeFilter | null) =>
  type === null ||
  (type === 'income' && c.kind === 'Income') ||
  (type === 'transfers' && c.kind === 'Transfer') ||
  (c.kind === 'Expense' && (type === 'spending' || type === 'ignored' || (type === 'fixed' && c.isFixed) || (type === 'flexible' && !c.isFixed)))

// Offered only while chosen, as from a link on Spending
const UNCATEGORIZED = { id: 'none', name: 'Uncategorized', icon: 'misc', kind: 'Expense', isFixed: false } as Category

export type SetFilters = ReturnType<typeof useTransactionFilters>['set']

export const TYPE_OPTIONS: { value: TypeFilter; label: string }[] = [
  { value: 'spending', label: 'Spending' },
  { value: 'flexible', label: 'Flexible spending' },
  { value: 'fixed', label: 'Fixed spending' },
  { value: 'income', label: 'Income' },
  { value: 'transfers', label: 'Transfers' },
  { value: 'ignored', label: 'Ignored' },
]

export const REVIEW_OPTIONS: { value: ReviewFilter; label: string }[] = [
  { value: 'unreviewed', label: 'Unreviewed' },
  { value: 'reviewed', label: 'Reviewed' },
  { value: 'skipped', label: 'Skipped' },
]

/** What the filters offer, on desktop and phone alike: Type narrows the categories */
export function useFilterChoices(filters: Filters, set: SetFilters) {
  const accounts = useAccounts().data ?? []
  const categories = useCategories().data ?? []
  const tags = useTags().data ?? []
  // Archived and merged ones are left out unless one is already chosen, as from an old link
  const usable = categories.filter((c) => (c.role === null && !c.archived && !c.mergedIntoId) || c.id === filters.category)
  if (filters.category === UNCATEGORIZED.id) usable.unshift(UNCATEGORIZED)
  const of = (kind: Category['kind']) => usable.filter((c) => c.kind === kind && fitsType(c, filters.type))

  const pickType = (type: TypeFilter | null) => {
    const chosen = categories.find((c) => c.id === filters.category)
    set({ type, category: chosen && fitsType(chosen, type) ? chosen.id : null })
  }

  return {
    tags,
    accounts: accounts.filter((a) => !a.archived || a.id === filters.account),
    spending: of('Expense'),
    income: of('Income'),
    neither: of('Transfer'),
    pickType,
  }
}
