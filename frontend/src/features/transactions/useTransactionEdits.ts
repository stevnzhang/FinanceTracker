import { useQueryClient, type InfiniteData } from '@tanstack/react-query'
import { useState } from 'react'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { useToast } from '../../design/useToast'
import { checked, RefusedError } from '../ledger/apiResult'
import { ledgerKeys } from '../ledger/useLedger'
import type { Transaction } from './useTransactions'

type EntryBody = components['schemas']['UpdateTransactionRequest']
type TransferBody = components['schemas']['UpdateTransferRequest']
type Page = components['schemas']['TransactionPage']

/** What an edit changes on a spending or income entry; a payee with no id is created */
export type EntryChange = {
  accountId?: string
  date?: string
  /** Negative for money out; only for an entry with one category */
  amount?: number
  categoryId?: string
  payee?: { id: string | null; name: string }
  notes?: string | null
}

export type TransferChange = Partial<TransferBody>

/** Why a save failed; Try again is offered only when the server couldn't be reached */
export type EditProblem = { message: string; retry?: () => void }

/** An entry as the update takes it */
function entryBody(t: Transaction): EntryBody {
  return {
    accountId: t.accountId,
    date: t.date,
    amount: t.amount,
    payeeId: t.payeeId,
    notes: t.notes,
    originalAmount: t.originalAmount,
    originalCurrency: t.originalCurrency,
    lines: t.lines.map((l) => ({ categoryId: l.categoryId ?? '', amount: l.amount })),
  }
}

/** A transfer as the update takes it, from whichever of its sides is shown */
export function transferBody(t: Transaction): TransferBody {
  const other = t.transferAccountId ?? ''
  const [fromAccountId, toAccountId] = t.amount < 0 ? [t.accountId, other] : [other, t.accountId]
  return { fromAccountId, toAccountId, date: t.date, amount: Math.abs(t.amount), notes: t.notes }
}

/** The row as it will be once saved, shown before the server answers */
function asEntry(t: Transaction, b: EntryBody): Transaction {
  const lines = b.lines.map((l, i) => ({ id: t.lines[i]?.id ?? crypto.randomUUID(), categoryId: l.categoryId, amount: l.amount }))
  return { ...t, accountId: b.accountId, date: b.date, amount: b.amount, payeeId: b.payeeId ?? null, notes: b.notes ?? null, lines }
}

/** A transfer side as it will be once saved; a side whose account moved stays on the same end */
function asSide(t: Transaction, b: TransferBody): Transaction {
  const incoming = t.accountId === b.toAccountId || (t.accountId !== b.fromAccountId && t.amount > 0)
  const common = { ...t, date: b.date, notes: b.notes ?? null }
  return incoming
    ? { ...common, accountId: b.toAccountId, transferAccountId: b.fromAccountId, amount: b.amount }
    : { ...common, accountId: b.fromAccountId, transferAccountId: b.toAccountId, amount: -b.amount }
}

const reason = (error: unknown) => (error instanceof RefusedError ? error.message : 'Could not reach Finance.')

/** Saves edits from the list at once, shows each in the list before the server answers, and offers Undo */
export function useTransactionEdits() {
  const queryClient = useQueryClient()
  const toast = useToast()
  const [problem, setProblem] = useState<EditProblem | null>(null)

  const refresh = () => {
    for (const queryKey of [['transactions'], ['balances']]) void queryClient.invalidateQueries({ queryKey })
  }
  const show = async (match: (t: Transaction) => boolean, update: (t: Transaction) => Transaction) => {
    await queryClient.cancelQueries({ queryKey: ['transactions', 'search'] })
    queryClient.setQueriesData({ queryKey: ['transactions', 'search'] }, (data: unknown) => {
      if (!data || typeof data !== 'object' || !('pages' in data)) return data
      const list = data as InfiniteData<Page>
      return { ...list, pages: list.pages.map((p) => ({ ...p, items: p.items.map((t) => (match(t) ? update(t) : t)) })) }
    })
  }

  const putEntry = async (t: Transaction, body: EntryBody) => {
    await show((x) => x.id === t.id, (x) => asEntry(x, body))
    try {
      checked(await api.PUT('/api/transactions/{id}', { params: { path: { id: t.id } }, body }))
    } finally {
      refresh()
    }
  }
  const putTransfer = async (t: Transaction, body: TransferBody) => {
    const id = t.transferGroupId ?? ''
    await show((x) => x.transferGroupId === id, (x) => asSide(x, body))
    try {
      checked(await api.PUT('/api/transfers/{id}', { params: { path: { id } }, body }))
    } finally {
      refresh()
    }
  }

  // Runs a save; on failure the list goes back to what the server has and the reason shows
  const attempt = async (save: () => Promise<void>): Promise<boolean> => {
    try {
      await save()
      setProblem(null)
      return true
    } catch (error) {
      const refused = error instanceof RefusedError
      setProblem({ message: reason(error), retry: refused ? undefined : () => void attempt(save) })
      return false
    }
  }

  /** A new payee starts with no usual category, since an edit changes only what was touched; its id is made once, so trying again can't add it twice */
  const payeeId = async (payee: { id: string | null; name: string }, id: string) => {
    if (payee.id) return payee.id
    checked(await api.POST('/api/payees', { body: { id, name: payee.name.trim(), defaultCategoryId: null } }))
    void queryClient.invalidateQueries({ queryKey: ledgerKeys.payees })
    return id
  }

  const changeEntry = (t: Transaction, change: EntryChange, message: string) => {
    const before = entryBody(t)
    const newPayeeId = crypto.randomUUID()
    return attempt(async () => {
      const body = { ...before }
      const single = before.lines.length === 1
      if (single && (change.amount !== undefined || change.categoryId)) {
        body.amount = change.amount ?? before.amount
        body.lines = [{ categoryId: change.categoryId ?? before.lines[0].categoryId, amount: body.amount }]
      }
      if (change.payee) body.payeeId = await payeeId(change.payee, newPayeeId)
      if (change.accountId) body.accountId = change.accountId
      if (change.date) body.date = change.date
      if (change.notes !== undefined) body.notes = change.notes
      await putEntry(t, body)
      toast(message, () => void attempt(() => putEntry(t, before)))
    })
  }

  const changeTransfer = (t: Transaction, change: TransferChange, message: string) => {
    const before = transferBody(t)
    return attempt(async () => {
      await putTransfer(t, { ...before, ...change })
      toast(message, () => void attempt(() => putTransfer(t, before)))
    })
  }

  return { changeEntry, changeTransfer, problem, dismiss: () => setProblem(null) }
}

export type TransactionEdits = ReturnType<typeof useTransactionEdits>
