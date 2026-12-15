import { useQuery, useQueryClient } from '@tanstack/react-query'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { addDays } from '../../design/dates'
import { ledgerKeys } from '../ledger/useLedger'
import type { Account } from './accountTypes'

type CreateAccount = components['schemas']['CreateAccountRequest']

const RECENT_DAYS = 90
const RECENT_COUNT = 5

/** A rule the server refused, with the field it names, such as "name" */
export class RefusedError extends Error {
  readonly errors: Record<string, string[]>

  constructor(errors: Record<string, string[]>) {
    super(Object.values(errors).flat()[0] ?? 'Could not save.')
    this.errors = errors
  }
}

/** Every account's balance and the summary totals at the end of today */
export function useBalances(today: string) {
  return useQuery({
    queryKey: ['balances', today],
    queryFn: async () => ok(await api.GET('/api/reports/balances', { params: { query: { asOf: today } } })),
  })
}

/** The account's latest transactions from the last 90 days, newest first */
export function useRecentTransactions(accountId: string, today: string) {
  return useQuery({
    queryKey: ['transactions', accountId, 'recent', today],
    queryFn: async () => {
      const query = { accountId, from: addDays(today, -RECENT_DAYS), to: today }
      return ok(await api.GET('/api/transactions', { params: { query } })).slice(-RECENT_COUNT).reverse()
    },
  })
}

/** Changes to accounts; each refreshes the accounts, balances and transactions it affects */
export function useAccountActions() {
  const queryClient = useQueryClient()
  const refresh = () =>
    Promise.all(
      [ledgerKeys.accounts, ['balances'], ['transactions']].map((queryKey) => queryClient.invalidateQueries({ queryKey })),
    )
  const path = (id: string) => ({ params: { path: { id } } })

  return {
    create: async (account: CreateAccount) => {
      ok(await api.POST('/api/accounts', { body: account }))
      await refresh()
    },
    remove: async (id: string) => {
      ok(await api.DELETE('/api/accounts/{id}', path(id)), true)
      await refresh()
    },
    archive: async (id: string) => {
      ok(await api.POST('/api/accounts/{id}/archive', path(id)))
      await refresh()
    },
    restore: async (id: string) => {
      ok(await api.POST('/api/accounts/{id}/restore', path(id)))
      await refresh()
    },
    setCountsAsSaving: async (a: Account, countsAsSaving: boolean) => {
      const { id, name, type, class: accountClass, institution, manualOnly, trackedBy, openingBalance, openingDate, lastFour } = a
      const body = { name, type, class: accountClass, institution, countsAsSaving, manualOnly, trackedBy, openingBalance, openingDate, lastFour }
      ok(await api.PUT('/api/accounts/{id}', { ...path(id), body }))
      await refresh()
    },
  }
}

function ok<T>(result: { data?: T; error?: unknown; response: Response }, empty = false): T {
  if (result.response.ok && (empty || result.data !== undefined)) return result.data as T
  const errors = (result.error as { errors?: Record<string, string[]> } | undefined)?.errors
  throw errors ? new RefusedError(errors) : new Error('Could not reach Finance.')
}
