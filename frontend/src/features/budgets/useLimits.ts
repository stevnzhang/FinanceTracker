import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { useTrend } from '../home/useHome'
import { checked } from '../ledger/apiResult'
import { useToday } from '../ledger/useLedger'

export type Limit = components['schemas']['LimitResponse']

/** A month's category limits with what is spent and left; month is "2027-01" */
export function useLimits(month: string, today: string) {
  return useQuery({
    // Under reports so whatever refreshes the totals refreshes these too
    queryKey: ['reports', 'limits', month, today],
    queryFn: async () => checked(await api.GET('/api/budgets', { params: { query: { month: `${month}-01`, today } } })),
    placeholderData: keepPreviousData,
  })
}

/** For setting limits: each category's limit now, undefined while loading, and what it usually spends in a full month */
export function useCurrentLimits() {
  const today = useToday()
  const month = today.slice(0, 7)
  const limits = useLimits(month, today)
  const trend = useTrend(month, today)

  return {
    limits: limits.data && new Map(limits.data.map((l) => [l.categoryId, l.limit])),
    // shortcut: a category with no spending in any month on show gets no hint, add an endpoint if that is missed
    usualOf: (categoryId: string, isFixed: boolean) =>
      // A flexible cost's usual on the current month is only for the days so far
      trend.data?.months
        .filter((m) => isFixed || !m.isCurrent)
        .flatMap((m) => m.categories)
        .find((c) => c.categoryId === categoryId)?.usual ?? null,
  }
}

/** Sets or, with null, removes a category's limit from the current month; returns how to undo it */
export function useSetLimit() {
  const queryClient = useQueryClient()
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['reports'] })

  return async (categoryId: string, amount: number | null) => {
    const params = { path: { categoryId } }
    const change = checked(await api.PUT('/api/budgets/{categoryId}', { params, body: { amount } }))
    await refresh()
    return async () => {
      if (change.hadRow) checked(await api.PUT('/api/budgets/{categoryId}', { params, body: { amount: change.previous } }))
      else checked(await api.DELETE('/api/budgets/{categoryId}', { params }), true)
      await refresh()
    }
  }
}
