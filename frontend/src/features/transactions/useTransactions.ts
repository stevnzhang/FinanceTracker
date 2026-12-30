import { keepPreviousData, useInfiniteQuery, useQuery } from '@tanstack/react-query'
import { useSearchParams } from 'react-router'
import { api } from '../../app/apiClient'
import type { components, operations } from '../../api/schema'
import { addMonths, daysInMonth } from '../../design/dates'
import { checked } from '../ledger/apiResult'

export type Transaction = components['schemas']['TransactionResponse']
type SearchQuery = NonNullable<operations['GetSearchTotals']['parameters']['query']>
type ServerType = NonNullable<components['schemas']['TransactionType']>

/** Flexible and fixed are the two parts of spending; ignored is what is left out of it */
export type TypeFilter = 'spending' | 'flexible' | 'fixed' | 'income' | 'transfers' | 'ignored'
export type ReviewFilter = 'unreviewed' | 'reviewed' | 'skipped'
export type ReviewStatus = components['schemas']['ReviewStatus']
/** high and low sort by amount; oldest is offered on phones only */
export type SortOrder = 'newest' | 'oldest' | 'high' | 'low'

export type Filters = {
  /** yyyy-mm, or null for all months */
  month: string | null
  /** A range of days (yyyy-mm-dd), as a link from Spending asks; only without a month */
  from: string | null
  to: string | null
  type: TypeFilter | null
  account: string | null
  category: string | null
  tag: string | null
  review: ReviewFilter | null
  q: string
}

const TYPES: Record<TypeFilter, ServerType> = { spending: 'Spending', flexible: 'Spending', fixed: 'Spending', income: 'Income', transfers: 'Transfer', ignored: 'Spending' }
const SORTS: Record<SortOrder, components['schemas']['TransactionSort']> = {
  newest: 'Newest',
  oldest: 'Oldest',
  high: 'AmountHighToLow',
  low: 'AmountLowToHigh',
}
const REVIEWS: Record<ReviewFilter, ReviewStatus> = { unreviewed: 'Unreviewed', reviewed: 'Reviewed', skipped: 'Skipped' }
const PAGE = 100

/** Filters, search and sort live in the address, so a link such as ?account= opens the list already narrowed */
export function useTransactionFilters() {
  const [params, setParams] = useSearchParams()
  const pick = <T extends string>(key: string, allowed: readonly T[]) => {
    const v = params.get(key)
    return allowed.includes(v as T) ? (v as T) : null
  }
  const month = params.get('month')
  // An id that isn't one is ignored rather than sent, as from an old or mistyped link
  const id = (key: string) => {
    const v = params.get(key)
    return v && /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(v) ? v : null
  }
  const day = (key: string) => {
    const v = params.get(key)
    return !month && v && /^\d{4}-\d{2}-\d{2}$/.test(v) ? v : null
  }
  const filters: Filters = {
    month: month && /^\d{4}-\d{2}$/.test(month) ? month : null,
    from: day('from'),
    to: day('to'),
    type: pick('type', ['spending', 'flexible', 'fixed', 'income', 'transfers', 'ignored'] as const),
    account: id('account'),
    // "none" stands for what still needs a category
    category: params.get('category') === 'none' ? 'none' : id('category'),
    tag: id('tag'),
    review: pick('review', ['unreviewed', 'reviewed', 'skipped'] as const),
    q: params.get('q') ?? '',
  }
  const sort: SortOrder = pick('sort', ['oldest', 'high', 'low'] as const) ?? 'newest'

  const set = (changes: Partial<Filters> & { sort?: SortOrder }, replace = false) => {
    setParams(
      (prev) => {
        const next = new URLSearchParams(prev)
        // Choosing a month replaces a range of days
        if ('month' in changes) {
          next.delete('from')
          next.delete('to')
        }
        for (const [key, value] of Object.entries(changes)) {
          if (value === null || value === '' || (key === 'sort' && value === 'newest')) next.delete(key)
          else next.set(key, value)
        }
        return next
      },
      { replace },
    )
  }
  const narrowed = filters.month !== null || filters.from !== null || filters.to !== null || filters.type !== null || filters.account !== null || filters.category !== null || filters.tag !== null || filters.review !== null

  return { filters, sort, set, narrowed }
}

/** The filters as the server's search takes them */
function asQuery(f: Filters): SearchQuery {
  return {
    from: f.month ? `${f.month}-01` : (f.from ?? undefined),
    to: f.month ? `${f.month}-${daysInMonth(f.month)}` : (f.to ?? undefined),
    accountId: f.account ?? undefined,
    categoryId: f.category && f.category !== 'none' ? f.category : undefined,
    uncategorized: f.category === 'none' || undefined,
    type: f.type ? TYPES[f.type] : undefined,
    tagId: f.tag ?? undefined,
    isFixed: f.type === 'fixed' ? true : f.type === 'flexible' ? false : undefined,
    ignored: f.type === 'ignored' || undefined,
    review: f.review ? REVIEWS[f.review] : undefined,
    q: f.q.trim() || undefined,
  }
}

/** The shown transactions, a page at a time as the list scrolls */
export function useTransactionList(filters: Filters, sort: SortOrder) {
  const query = { ...asQuery(filters), sort: SORTS[sort] }
  return useInfiniteQuery({
    queryKey: ['transactions', 'search', query],
    queryFn: async ({ pageParam }) =>
      checked(await api.GET('/api/transactions/search', { params: { query: { ...query, offset: pageParam, limit: PAGE } } })),
    initialPageParam: 0,
    getNextPageParam: (last) => last.next ?? undefined,
    placeholderData: keepPreviousData,
  })
}

/** The id of everything the filters show, loaded or not */
export const fetchShownIds = async (filters: Filters) => checked(await api.GET('/api/transactions/search/ids', { params: { query: asQuery(filters) } }))

/** Count, spent and income of everything the filters show, added up by the server */
export function useTransactionTotals(filters: Filters) {
  const query = asQuery(filters)
  return useQuery({
    queryKey: ['transactions', 'totals', query],
    queryFn: async () => checked(await api.GET('/api/transactions/search/totals', { params: { query } })),
    placeholderData: keepPreviousData,
  })
}

/** Months to offer, newest first: from this month (or a later dated entry) back to the first transaction */
export function useTransactionMonths(today: string) {
  const end = (sort: 'Newest' | 'Oldest') => ({
    queryKey: ['transactions', 'search', 'end', sort],
    queryFn: async () =>
      checked(await api.GET('/api/transactions/search', { params: { query: { sort, limit: 1 } } })).items[0]?.date ?? null,
  })
  const first = useQuery(end('Oldest'))
  const last = useQuery(end('Newest'))

  const top = [today, last.data ?? today].sort()[1].slice(0, 7)
  const bottom = (first.data ?? today).slice(0, 7)
  const months: string[] = []
  for (let m = top; m >= bottom; m = addMonths(`${m}-01`, -1).slice(0, 7)) months.push(m)
  return months
}

/** A transfer is listed once, by either side, so its group keeps the row in place while an edit swaps the side shown */
export const rowKey = (t: { id: string; transferGroupId?: string | null }) => t.transferGroupId ?? t.id

/** Groups a list already in date order under its days, keeping the order within each day */
export function byDay(items: Transaction[]): { date: string; items: Transaction[] }[] {
  const days: { date: string; items: Transaction[] }[] = []
  for (const t of items) {
    const day = days.at(-1)
    if (day?.date === t.date) day.items.push(t)
    else days.push({ date: t.date, items: [t] })
  }
  return days
}
