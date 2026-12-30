import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useLocation, useNavigate, useSearchParams } from 'react-router'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { addDays, addMonths, monthLabel, monthName, monthShort, rangeLabel, shortDay } from '../../design/dates'
import type { Drill } from '../home/useHome'
import { checked } from '../ledger/apiResult'

export type SpendingReport = components['schemas']['SpendingReportResponse']
export type SpendingPeriod = components['schemas']['SpendingPeriod']
export type PeriodKind = components['schemas']['PeriodKind']
/** Custom is two picked days */
export type Shown = PeriodKind | 'Custom'

const KINDS: Record<string, PeriodKind> = { week: 'Week', year: 'Year' }
const isDay = (v: string | null): v is string => v !== null && /^\d{4}-(0[1-9]|1[0-2])-(0[1-9]|[12]\d|3[01])$/.test(v)

/** The period, or two picked days, and the bills switch, kept in the address so Back returns to them; this month without any */
export function usePeriod(today: string) {
  const [params, setParams] = useSearchParams()
  const [first, last] = [params.get('from'), params.get('to')]
  const custom = isDay(first) && isDay(last) && first <= last && last <= today
  const by: Shown = custom ? 'Custom' : (KINDS[params.get('by') ?? ''] ?? 'Month')
  const asked = params.get('day')
  const day = custom ? first : isDay(asked) && asked < today ? asked : today
  const to = custom ? last : undefined
  const includeBills = params.get('bills') !== '0'
  const view: 'categories' | 'tags' = params.get('view') === 'tags' ? 'tags' : 'categories'

  const show = (next: { by?: Shown; day?: string; to?: string; bills?: boolean; view?: 'categories' | 'tags' }) => {
    const { by: kind, day: on, to: end, bills, view: list } = { by, day, to, bills: includeBills, view, ...next }
    const address = new URLSearchParams()
    if (kind === 'Custom') {
      address.set('from', on)
      address.set('to', end ?? on)
    } else {
      if (kind !== 'Month') address.set('by', kind.toLowerCase())
      if (on < today) address.set('day', on)
    }
    if (!bills) address.set('bills', '0')
    if (list === 'tags') address.set('view', 'tags')
    setParams(address, { replace: true })
  }
  return { by, day, to, includeBills, view, show }
}

const LISTS = ['income', 'fixed', 'flexible', 'uncategorized', 'ignored', 'transfers'] as const

const isId = (value: string | null): value is string => value !== null && /^[0-9a-f-]{36}$/i.test(value)

/** The list open over Spending and a payee's purchases over that, each its own step in the address, so Back closes one and leaves what is under it where it was */
export function useOpenList(includeBills: boolean) {
  const [params, setParams] = useSearchParams()
  const location = useLocation()
  const navigate = useNavigate()
  const asked = params.get('list')
  const kind = LISTS.find((k) => k === asked)
  const tag = asked?.startsWith('tag-') ? asked.slice(4) : null
  const list: Drill | null = kind ? { kind } : isId(asked) ? { kind: 'category', id: asked } : isId(tag) ? { kind: 'tag', id: tag, bills: includeBills } : null
  const payee = params.get('payee')

  const push = (key: 'list' | 'payee', value: string) => {
    const next = new URLSearchParams(params)
    next.set(key, value)
    setParams(next, { state: { opened: true } })
  }
  // Back closes a screen by itself, which reports its own closing too, so only one still in the address steps back
  const close = (key: 'list' | 'payee') => {
    if (!params.has(key)) return
    // Opened by a link rather than from here, so there is no step to go back to
    if (!location.state?.opened) {
      const next = new URLSearchParams(params)
      next.delete(key)
      return setParams(next, { replace: true })
    }
    void navigate(-1)
  }
  return {
    list,
    frequentOpen: asked === 'frequent',
    payeeId: isId(payee) ? payee : null,
    openList: (drill: Drill) => push('list', drill.kind === 'category' ? drill.id : drill.kind === 'tag' ? `tag-${drill.id}` : drill.kind),
    openFrequent: () => push('list', 'frequent'),
    openPayee: (id: string) => push('payee', id),
    closeList: () => close('list'),
    closePayee: () => close('payee'),
  }
}

/** Every period with its income and spending; not kept from one kind to the next, as they don't line up */
export const useSpendingPeriods = (by: PeriodKind, today: string) =>
  useQuery({
    queryKey: ['reports', 'spending-periods', by, today],
    queryFn: async () => checked(await api.GET('/api/reports/spending/periods', { params: { query: { by, today } } })),
  })

export const useSpendingReport = (shown: Shown, day: string, to: string | undefined, today: string, includeBills: boolean) => {
  const by = shown === 'Custom' ? undefined : shown
  return useQuery({
    queryKey: ['reports', 'spending', by, day, to, today, includeBills],
    queryFn: async () => checked(await api.GET('/api/reports/spending', { params: { query: { by, day, to, today, includeBills } } })),
    placeholderData: keepPreviousData,
  })
}

/** "Dec 20 – Dec 26", "December 2026" or "2026" */
export const periodLabel = (by: PeriodKind, from: string, today: string) =>
  by === 'Week' ? rangeLabel(from, addDays(from, 6), today) : by === 'Month' ? monthLabel(from) : from.slice(0, 4)

/** Under a small bar: a week's first day, a month with its year only when it isn't this year, or a year */
export const periodShort = (by: PeriodKind, from: string, today: string) => {
  if (by === 'Year') return from.slice(0, 4)
  const thisYear = from.slice(0, 4) === today.slice(0, 4)
  if (by === 'Month') return thisYear ? monthName(from) : monthShort(from)
  return shortDay(from, from)
}

/** The period before, as a change names it: "week of Dec 13", "Nov" or "2025" */
export const previousLabel = (by: PeriodKind, from: string, today: string) =>
  by === 'Week' ? `week of ${shortDay(addDays(from, -7), today)}` : by === 'Month' ? periodShort(by, addMonths(from, -1), today) : String(Number(from.slice(0, 4)) - 1)
