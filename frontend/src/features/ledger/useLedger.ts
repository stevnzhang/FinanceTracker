import { useQuery } from '@tanstack/react-query'
import { api } from '../../app/apiClient'
import { todayIn } from '../../design/dates'
import { useSession } from '../auth/useSession'

// Server data shared by several screens; each list is small, so it is fetched whole and cached

/** Cache keys, so a screen that changes a list can refresh it */
export const ledgerKeys = {
  accounts: ['accounts'] as const,
  categories: ['categories'] as const,
  payees: ['payees'] as const,
  frequentPayees: ['payees', 'frequent'] as const,
}

export function useAccounts() {
  return useQuery({
    queryKey: ledgerKeys.accounts,
    queryFn: async () => unwrap(await api.GET('/api/accounts', { params: { query: { includeArchived: true } } })),
  })
}

/** Archived ones too, since past transactions still show their names; pickers leave them out */
export function useCategories() {
  return useQuery({
    queryKey: ledgerKeys.categories,
    queryFn: async () => unwrap(await api.GET('/api/categories', { params: { query: { includeArchived: true } } })),
  })
}

/** Archived ones too, since past transactions still show their names; pickers leave them out */
export function usePayees() {
  return useQuery({
    queryKey: ledgerKeys.payees,
    queryFn: async () => unwrap(await api.GET('/api/payees', { params: { query: { includeArchived: true } } })),
  })
}

/** The payees used most in the last 60 days, most used first */
export function useFrequentPayees() {
  return useQuery({
    queryKey: ledgerKeys.frequentPayees,
    queryFn: async () => unwrap(await api.GET('/api/payees/frequent', { params: { query: { limit: 5 } } })),
  })
}

const DEVICE_ZONE = Intl.DateTimeFormat().resolvedOptions().timeZone

/** The configured time zone, or the device's until the session has loaded */
export function useTimeZone(): string {
  return useSession().data?.timeZone ?? DEVICE_ZONE
}

/** Today in the configured time zone as yyyy-mm-dd, which new entries default to */
export function useToday(): string {
  return todayIn(useTimeZone())
}

function unwrap<T>(result: { data?: T; error?: unknown }): T {
  if (result.error !== undefined || result.data === undefined) throw new Error('Could not reach Finance.')
  return result.data
}
