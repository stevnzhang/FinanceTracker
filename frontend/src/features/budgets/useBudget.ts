import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { checked } from '../ledger/apiResult'

export type Budget = components['schemas']['MonthBudgetResponse']
export type BudgetKind = components['schemas']['BudgetKind']

/** Whose own screen is open; a category without an id is Uncategorized */
export type Part = { part: 'Income' | 'Bills' | 'Spending' | 'EverythingElse' } | { part: 'Category'; categoryId: string | null }

/** A month's whole budget; month is "2027-01" */
export function useBudget(month: string, today: string) {
  return useQuery({
    // Under reports so whatever refreshes the totals refreshes this too
    queryKey: ['reports', 'budget', month, today],
    queryFn: async () => checked(await api.GET('/api/budgets/month', { params: { query: { month: `${month}-01`, today } } })),
    placeholderData: keepPreviousData,
  })
}

/** Up to twelve months, oldest first, with how much of each budget is spent */
export function useBudgetMonths(today: string) {
  return useQuery({
    queryKey: ['reports', 'budget-months', today],
    queryFn: async () => checked(await api.GET('/api/budgets/months', { params: { query: { today } } })),
  })
}

/** Twelve months of one part of the budget, and the transactions of the month on show */
export function useBudgetDetail(of: Part, month: string, today: string) {
  const query = { part: of.part, categoryId: of.part === 'Category' ? (of.categoryId ?? undefined) : undefined, month: `${month}-01`, today }
  return useQuery({
    queryKey: ['reports', 'budget-detail', query],
    queryFn: async () => checked(await api.GET('/api/budgets/detail', { params: { query } })),
    placeholderData: keepPreviousData,
  })
}

/** Sets an amount from the current month, or with null goes back to the one worked out; returns how to undo it */
export function useSetBudgetAmount() {
  const queryClient = useQueryClient()
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['reports'] })

  return async (what: 'Income' | 'Bills' | 'EverythingElse', amount: number | null) => {
    // Everything Else is what the limits leave, so it is saved as the whole spending budget
    const kind: BudgetKind = what === 'EverythingElse' ? 'Spending' : what
    const params = { path: { kind } }
    const change = checked(
      what === 'EverythingElse'
        ? await api.PUT('/api/budgets/everything-else', { body: { amount } })
        : await api.PUT('/api/budgets/amounts/{kind}', { params, body: { amount } }),
    )
    await refresh()
    return async () => {
      if (change.hadRow) checked(await api.PUT('/api/budgets/amounts/{kind}', { params, body: { amount: change.previous } }))
      else checked(await api.DELETE('/api/budgets/amounts/{kind}', { params }), true)
      await refresh()
    }
  }
}
