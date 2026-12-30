import { keepPreviousData, useInfiniteQuery, useQuery } from '@tanstack/react-query'
import { useSearchParams } from 'react-router'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { daysInMonth } from '../../design/dates'
import { checked } from '../ledger/apiResult'

export type Summary = components['schemas']['PeriodSummaryResponse']
export type TrendMonth = components['schemas']['TrendMonth']
export type TrendCategory = components['schemas']['TrendCategory']

/** What a figure on Home or Spending adds up, which its drawer lists */
export type Drill = { kind: 'flexible' | 'fixed' | 'total' | 'income' | 'uncategorized' | 'ignored' | 'transfers' } | { kind: 'category'; id: string } | { kind: 'tag'; id: string; bills: boolean } | { kind: 'purchases'; id: string; name: string; bills: boolean }

/** The month on show, kept in the address so Back returns to the one before; a month after this one is ignored */
export function useMonth(today: string) {
  const [params, setParams] = useSearchParams()
  const current = today.slice(0, 7)
  const asked = params.get('month')
  const month = asked && /^\d{4}-(0[1-9]|1[0-2])$/.test(asked) && asked < current ? asked : current
  const setMonth = (next: string) => {
    if (next !== month) setParams(next === current ? {} : { month: next })
  }
  // The month so far ends today, so later entries don't count yet
  const to = month === current ? today : `${month}-${daysInMonth(month)}`
  return { month, setMonth, isCurrent: month === current, from: `${month}-01`, to }
}

export function useSummary(from: string, to: string) {
  return useQuery({
    queryKey: ['reports', 'summary', from, to],
    queryFn: async () => checked(await api.GET('/api/reports/summary', { params: { query: { from, to } } })),
    placeholderData: keepPreviousData,
  })
}

/** Six months of flexible spending beside the usual */
export function useTrend(month: string, today: string) {
  return useQuery({
    queryKey: ['reports', 'trend', month, today],
    queryFn: async () => checked(await api.GET('/api/reports/trend', { params: { query: { month: `${month}-01`, today } } })),
    placeholderData: keepPreviousData,
  })
}

const PAGE = 100

const DRILL_TYPES: Partial<Record<Drill['kind'], components['schemas']['TransactionType']>> = {
  total: 'Spending',
  income: 'Income',
  ignored: 'Spending',
  transfers: 'Transfer',
  tag: 'Spending',
}

/** The transactions behind a figure, a page at a time as the drawer scrolls */
export function useDrill(drill: Drill, from: string, to: string) {
  const query = {
    from,
    to,
    categoryId: drill.kind === 'category' ? drill.id : undefined,
    tagId: drill.kind === 'tag' ? drill.id : undefined,
    type: DRILL_TYPES[drill.kind],
    isFixed: drill.kind === 'fixed' ? true : drill.kind === 'flexible' || ((drill.kind === 'purchases' || drill.kind === 'tag') && !drill.bills) ? false : undefined,
    uncategorized: drill.kind === 'uncategorized' || undefined,
    ignored: drill.kind === 'ignored' || undefined,
    purchasesFrom: drill.kind === 'purchases' ? drill.id : undefined,
  }
  return useInfiniteQuery({
    queryKey: ['transactions', 'search', 'drill', query],
    queryFn: async ({ pageParam }) =>
      checked(await api.GET('/api/transactions/search', { params: { query: { ...query, offset: pageParam, limit: PAGE } } })),
    initialPageParam: 0,
    getNextPageParam: (last) => last.next ?? undefined,
  })
}

/** The same figure as a filtered Transactions list, over a month (yyyy-mm) or a range of days */
export function transactionsLink(drill: Drill, period: string | { from: string; to: string }) {
  const params = new URLSearchParams(typeof period === 'string' ? { month: period } : period)
  if (drill.kind === 'category') params.set('category', drill.id)
  else if (drill.kind === 'uncategorized') params.set('category', 'none')
  else if (drill.kind === 'tag') {
    params.set('tag', drill.id)
    params.set('type', drill.bills ? 'spending' : 'flexible')
  }
  else if (drill.kind === 'purchases') {
    params.set('q', drill.name)
    params.set('type', drill.bills ? 'spending' : 'flexible')
  } else params.set('type', drill.kind === 'total' ? 'spending' : drill.kind)
  return `/transactions?${params}`
}
