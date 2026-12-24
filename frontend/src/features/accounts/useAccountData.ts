import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { checked } from '../ledger/apiResult'
import { ledgerKeys } from '../ledger/useLedger'
import { byDay } from '../transactions/useTransactions'
import type { Account } from './accountTypes'

type CreateAccount = components['schemas']['CreateAccountRequest']
type UpdateAccount = components['schemas']['UpdateAccountRequest']

const RECENT_COUNT = 5
// Each day comes in the order it happened, so enough is loaded to reach the end of a busy day
const RECENT_LOADED = 50

/** Every account's balance and the summary totals at the end of a day */
export function useBalances(asOf: string) {
  return useQuery({
    queryKey: ['reports', 'balances', asOf],
    queryFn: async () => checked(await api.GET('/api/reports/balances', { params: { query: { asOf } } })),
    placeholderData: keepPreviousData,
  })
}

/** The account's latest transactions up to today, newest first */
export function useRecentTransactions(accountId: string, today: string) {
  return useQuery({
    queryKey: ['transactions', accountId, 'recent', today],
    queryFn: async () => {
      const query = { accountId, to: today, limit: RECENT_LOADED }
      const { items } = checked(await api.GET('/api/transactions/search', { params: { query } }))
      return byDay(items).flatMap((d) => [...d.items].reverse()).slice(0, RECENT_COUNT)
    },
  })
}

/** Changes to accounts; each refreshes what it affects, the Inbox too since archiving takes the account's imports out of it */
export function useAccountActions() {
  const queryClient = useQueryClient()
  const refresh = () =>
    Promise.all(
      [ledgerKeys.accounts, ['reports'], ['transactions'], ['inbox']].map((queryKey) => queryClient.invalidateQueries({ queryKey })),
    )
  const path = (id: string) => ({ params: { path: { id } } })

  return {
    create: async (account: CreateAccount) => {
      checked(await api.POST('/api/accounts', { body: account }))
      await refresh()
    },
    remove: async (id: string) => {
      checked(await api.DELETE('/api/accounts/{id}', path(id)), true)
      await refresh()
    },
    archive: async (id: string) => {
      checked(await api.POST('/api/accounts/{id}/archive', path(id)))
      await refresh()
    },
    restore: async (id: string) => {
      checked(await api.POST('/api/accounts/{id}/restore', path(id)))
      await refresh()
    },
    /** Saves the account as given with the patch applied; update(a, {}) puts back a snapshot, which is how Undo works */
    update: async (a: Account, patch: Partial<UpdateAccount>) => {
      const { id, name, type, class: accountClass, institution, countsAsSaving, manualOnly, trackedBy, openingBalance, openingDate, lastFour } = a
      const body = { name, type, class: accountClass, institution, countsAsSaving, manualOnly, trackedBy, openingBalance, openingDate, lastFour, ...patch }
      checked(await api.PUT('/api/accounts/{id}', { ...path(id), body }))
      await refresh()
    },
    /** Every open account, first to last; the list shows the new order before it is saved */
    reorder: async (ids: string[]) => {
      await queryClient.cancelQueries({ queryKey: ledgerKeys.accounts })
      queryClient.setQueryData<Account[]>(ledgerKeys.accounts, (current) => {
        const place = (a: Account) => (ids.includes(a.id) ? ids.indexOf(a.id) : ids.length)
        return current && [...current].sort((a, b) => place(a) - place(b))
      })
      try {
        checked(await api.PUT('/api/accounts/order', { body: { ids } }), true)
      } finally {
        await queryClient.invalidateQueries({ queryKey: ledgerKeys.accounts })
      }
    },
    startBeforeHistory: async (id: string) => {
      const started = checked(await api.POST('/api/accounts/{id}/start-before-history', path(id)))
      await refresh()
      return started
    },
    /** Balance is signed as stored, so what a card owes is negative */
    adjust: async (id: string, balance: number) => {
      const added = checked(await api.POST('/api/accounts/{id}/adjust', { ...path(id), body: { id: crypto.randomUUID(), balance } }))
      await refresh()
      return added
    },
    removeTransaction: async (id: string) => {
      checked(await api.DELETE('/api/transactions/{id}', path(id)), true)
      await refresh()
    },
  }
}
