import type { Category } from '../quick-add/useQuickAddData'
import { useAccounts, useCategories } from '../ledger/useLedger'
import type { Filters, TypeFilter, useTransactionFilters } from './useTransactions'

export type SetFilters = ReturnType<typeof useTransactionFilters>['set']

export const TYPE_OPTIONS: { value: TypeFilter; label: string }[] = [
  { value: 'spending', label: 'Spending' },
  { value: 'income', label: 'Income' },
  { value: 'transfers', label: 'Transfers' },
]

/** What the filters offer, on desktop and phone alike: Type narrows the categories, and Transfers have none */
export function useFilterChoices(filters: Filters, set: SetFilters) {
  const accounts = useAccounts().data ?? []
  const categories = useCategories().data ?? []
  // Archived and merged ones are left out unless one is already chosen, as from an old link
  const usable = categories.filter((c) => (c.role === null && !c.archived && !c.mergedIntoId) || c.id === filters.category)
  const of = (kind: Category['kind']) => usable.filter((c) => c.kind === kind)

  const pickType = (type: TypeFilter | null) => {
    const kind = categories.find((c) => c.id === filters.category)?.kind
    const fits = !type || (type === 'spending' && kind === 'Expense') || (type === 'income' && kind === 'Income')
    set({ type, category: fits ? filters.category : null })
  }

  return {
    accounts: accounts.filter((a) => !a.archived || a.id === filters.account),
    spending: filters.type === 'income' || filters.type === 'transfers' ? [] : of('Expense'),
    income: filters.type === 'spending' || filters.type === 'transfers' ? [] : of('Income'),
    pickType,
  }
}
