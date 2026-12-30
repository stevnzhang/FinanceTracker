import { useQueryClient } from '@tanstack/react-query'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import type { PickerOption } from '../../design/Picker'
import { moneyText } from '../../design/moneyText'
import { mask, typeIcon, type Account } from '../accounts/accountTypes'
import { useBalances } from '../accounts/useAccountData'
import { checked } from '../ledger/apiResult'
import { ledgerKeys, useAccounts } from '../ledger/useLedger'

export type Payee = components['schemas']['PayeeResponse']
export type Category = components['schemas']['CategoryResponse']

const LAST_ACCOUNT = 'quick-add-account'
const MAX_MATCHES = 5

/** Active payees whose name holds the typed text, those starting with it first */
export function matchPayees(payees: Payee[], typed: string): Payee[] {
  const query = typed.trim().toLowerCase()
  return payees
    .filter((p) => !p.archived && !p.mergedIntoId && p.name.toLowerCase().includes(query))
    .sort((a, b) => Number(!a.name.toLowerCase().startsWith(query)) - Number(!b.name.toLowerCase().startsWith(query)))
    .slice(0, MAX_MATCHES)
}

/** The active payee with exactly this name, any case */
export function payeeNamed(payees: Payee[], name: string): Payee | undefined {
  const wanted = name.trim().toLowerCase()
  return payees.find((p) => !p.mergedIntoId && !p.archived && p.name.toLowerCase() === wanted)
}

/** The account used last on this device, which the next entry starts with */
export const rememberedAccount = () => localStorage.getItem(LAST_ACCOUNT)
export const rememberAccount = (id: string) => localStorage.setItem(LAST_ACCOUNT, id)

/** Open accounts as picker choices, each with its balance as of today */
export function useAccountChoices(today: string) {
  const accounts = useAccounts()
  const balances = useBalances(today)
  const open = (accounts.data ?? []).filter((a) => !a.archived)

  const detail = (a: Account) => {
    if (a.trackedBy === 'Balance') return 'Balance tracked later'
    const balance = balances.data?.accounts.find((b) => b.accountId === a.id)?.balance ?? 0
    return a.class === 'Liability' ? `You owe ${moneyText(-balance)}` : `Balance ${moneyText(balance)}`
  }
  const choice = (a: Account): PickerOption<string> => ({
    value: a.id,
    label: [a.name, mask(a)].filter(Boolean).join(' '),
    detail: detail(a),
    icon: typeIcon(a.type),
  })
  const owed = (id: string) => {
    const a = open.find((x) => x.id === id)
    const balance = balances.data?.accounts.find((b) => b.accountId === id)?.balance ?? 0
    return a?.class === 'Liability' && balance < 0 ? -balance : null
  }

  const failed = accounts.isError || balances.isError
  const retry = () => {
    void accounts.refetch()
    void balances.refetch()
  }
  const retrying = accounts.isFetching || balances.isFetching

  return { ready: accounts.data !== undefined && balances.data !== undefined, failed, retry, retrying, accounts: open, choice, owed }
}

type Entry = {
  accountId: string
  date: string
  /** Negative for money out */
  amount: number
  payeeId: string | null
  payeeName: string
  categoryId: string
  notes: string | null
}

/** Ids made by the form, so a retry can send the same ones */
export type EntryIds = { entry: string; payee: string }

/** The server ignores an id it already has, so saving the same entry again after a lost answer must send the same ids */
export function entryIds() {
  let last: { what: string; ids: EntryIds } | null = null
  return {
    for: (...what: unknown[]) => {
      const key = JSON.stringify(what)
      if (last?.what !== key) last = { what: key, ids: { entry: crypto.randomUUID(), payee: crypto.randomUUID() } }
      return last.ids
    },
    saved: () => {
      last = null
    },
  }
}

type Move = { fromAccountId: string; toAccountId: string; date: string; amount: number; notes: string | null }

/** Saving from Quick add; each returns the new id so the toast can undo it */
export function useQuickAddActions() {
  const queryClient = useQueryClient()
  const refresh = () =>
    Promise.all([['reports'], ['transactions'], ledgerKeys.payees].map((queryKey) => queryClient.invalidateQueries({ queryKey })))

  return {
    addEntry: async (e: Entry, ids: EntryIds) => {
      let payeeId = e.payeeId
      if (!payeeId) {
        // A new payee keeps the category picked now as its usual one
        payeeId = checked(await api.POST('/api/payees', { body: { id: ids.payee, name: e.payeeName, defaultCategoryId: e.categoryId } })).id
        void queryClient.invalidateQueries({ queryKey: ledgerKeys.payees })
      }
      const id = ids.entry
      const lines = [{ categoryId: e.categoryId, amount: e.amount, tagIds: [] }]
      const body = { id, accountId: e.accountId, date: e.date, amount: e.amount, payeeId, notes: e.notes, originalAmount: null, originalCurrency: null, lines }
      checked(await api.POST('/api/transactions', { body }))
      await refresh()
      return id
    },
    removeEntry: async (id: string) => {
      checked(await api.DELETE('/api/transactions/{id}', { params: { path: { id } } }), true)
      await refresh()
    },
    addMove: async (m: Move, ids: EntryIds) => {
      const id = ids.entry
      checked(await api.POST('/api/transfers', { body: { id, ...m } }))
      await refresh()
      return id
    },
    removeMove: async (id: string) => {
      checked(await api.DELETE('/api/transfers/{id}', { params: { path: { id } } }), true)
      await refresh()
    },
  }
}
