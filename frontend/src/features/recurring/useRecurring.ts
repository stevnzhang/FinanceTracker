import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import type { IconName } from '../../design/icons'
import { iconOf } from '../../design/icons'
import { checked } from '../ledger/apiResult'
import { useAccounts, useCategories, useToday } from '../ledger/useLedger'

export type Recurring = components['schemas']['RecurringResponse']
export type Item = components['schemas']['RecurringItem']
export type ItemType = components['schemas']['RecurringType']
export type Frequency = components['schemas']['RecurringFrequency']
export type ItemChanges = components['schemas']['EditRecurringRequest']

export const TYPE_LABELS: Record<ItemType, string> = {
  Bill: 'Bills and subscriptions',
  Income: 'Income',
  CardPayment: 'Card payments',
  Transfer: 'Transfers',
}

export const FREQUENCY_LABELS: Record<Frequency, string> = {
  Weekly: 'Weekly',
  Biweekly: 'Every 2 weeks',
  Monthly: 'Monthly',
  Quarterly: 'Quarterly',
  Yearly: 'Yearly',
}

// Under reports so whatever refreshes the totals refreshes these too
export function useRecurring() {
  const today = useToday()
  return useQuery({
    queryKey: ['reports', 'recurring', today],
    queryFn: async () => checked(await api.GET('/api/recurring', { params: { query: { today } } })),
  })
}

/** month is "2027-01" */
export function useRecurringCalendar(month: string) {
  const today = useToday()
  return useQuery({
    queryKey: ['reports', 'recurring', 'calendar', month, today],
    queryFn: async () => checked(await api.GET('/api/recurring/calendar', { params: { query: { month: `${month}-01`, today } } })),
    placeholderData: keepPreviousData,
  })
}

/** What an item cost each month, and every charge of it */
export function useRecurringHistory(key: string) {
  const today = useToday()
  return useQuery({
    queryKey: ['reports', 'recurring', 'history', key, today],
    queryFn: async () => checked(await api.GET('/api/recurring/{key}/history', { params: { path: { key }, query: { today } } })),
  })
}

export function useRecurringActions() {
  const today = useToday()
  const queryClient = useQueryClient()
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['reports', 'recurring'] })
  const at = (key: string) => ({ path: { key }, query: { today } })

  return {
    edit: async (key: string, body: ItemChanges) => {
      checked(await api.PUT('/api/recurring/{key}', { params: at(key), body }), true)
      await refresh()
    },
    activate: async (key: string) => {
      checked(await api.POST('/api/recurring/{key}/activate', { params: at(key) }), true)
      await refresh()
    },
    hide: async (key: string) => {
      checked(await api.POST('/api/recurring/{key}/hide', { params: at(key) }), true)
      await refresh()
    },
    restore: async (key: string) => {
      checked(await api.POST('/api/recurring/{key}/restore', { params: at(key) }), true)
      await refresh()
    },
  }
}

/** How an item is shown: its category's icon, or the transfer one, and its account */
export function useItemLooks() {
  const accounts = useAccounts().data ?? []
  const categories = useCategories().data ?? []
  return {
    accountName: (id: string) => accounts.find((a) => a.id === id)?.name ?? '',
    categoryName: (id: string | null) => categories.find((c) => c.id === id)?.name ?? 'Uncategorized',
    icon: (item: Item): { icon: IconName; kind: 'expense' | 'income' | 'transfer' } => ({
      icon: iconOf(categories.find((c) => c.id === item.categoryId)),
      kind: item.type === 'Income' ? 'income' : item.type === 'Bill' ? 'expense' : 'transfer',
    }),
  }
}

export const isNeutral = (type: ItemType) => type === 'CardPayment' || type === 'Transfer'
