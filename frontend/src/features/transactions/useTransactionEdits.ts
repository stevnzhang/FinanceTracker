import { useQueryClient, type InfiniteData } from '@tanstack/react-query'
import { useState } from 'react'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { useToast } from '../../design/useToast'
import { checked, RefusedError } from '../ledger/apiResult'
import { ledgerKeys } from '../ledger/useLedger'
import { rowKey, type ReviewStatus, type Transaction } from './useTransactions'

type EntryBody = components['schemas']['UpdateTransactionRequest']
type TransferBody = components['schemas']['UpdateTransferRequest']
type Page = components['schemas']['TransactionPage']
type MoveBody = components['schemas']['MoveTransactionRequest']

/** What an edit changes on a spending or income entry; a payee with no id is created */
export type EntryChange = {
  accountId?: string
  date?: string
  /** Negative for money out; only for an entry with one category */
  amount?: number
  categoryId?: string
  /** Replaces every line, with amount as their sum */
  lines?: EntryBody['lines']
  payee?: { id: string | null; name: string }
  notes?: string | null
  ignored?: components['schemas']['IgnoredFrom']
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
    ignored: t.ignored,
    lines: t.lines.map((l) => ({ categoryId: l.categoryId, amount: l.amount, tagIds: l.tagIds })),
  }
}

/** A transfer as the update takes it, from whichever of its sides is shown; with no date, each side keeps its own */
export function transferBody(t: Transaction): TransferBody {
  const other = t.transferAccountId ?? ''
  const [fromAccountId, toAccountId] = t.amount < 0 ? [t.accountId, other] : [other, t.accountId]
  return { fromAccountId, toAccountId, date: null, amount: Math.abs(t.amount), notes: t.notes }
}

/** The row as it will be once saved, shown before the server answers */
function asEntry(t: Transaction, b: EntryBody): Transaction {
  const lines = b.lines.map((l, i) => ({ id: t.lines[i]?.id ?? crypto.randomUUID(), categoryId: l.categoryId, amount: l.amount, tagIds: l.tagIds ?? [] }))
  return { ...t, accountId: b.accountId, date: b.date, amount: b.amount, payeeId: b.payeeId ?? null, notes: b.notes ?? null, lines, ignored: b.ignored ?? t.ignored }
}

/** A transfer side as it will be once saved; a side whose account moved stays on the same end */
function asSide(t: Transaction, b: TransferBody): Transaction {
  const incoming = t.accountId === b.toAccountId || (t.accountId !== b.fromAccountId && t.amount > 0)
  const date = (incoming ? (b.toDate ?? b.date) : b.date) ?? t.date
  const common = { ...t, date, notes: b.notes ?? null }
  return incoming
    ? { ...common, accountId: b.toAccountId, transferAccountId: b.fromAccountId, amount: b.amount }
    : { ...common, accountId: b.fromAccountId, transferAccountId: b.toAccountId, amount: -b.amount }
}

/**
 * The list with a row at the end of its day, where the server puts a row whose date changed.
 * A list that isn't in date order (sorted by amount) keeps the row where it was
 */
function atDayEnd(items: Transaction[], row: Transaction): Transaction[] {
  const rest = items.filter((x) => rowKey(x) !== rowKey(row))
  const dates = rest.map((x) => x.date)
  const newest = dates.every((d, i) => i === 0 || dates[i - 1] >= d)
  const oldest = dates.every((d, i) => i === 0 || dates[i - 1] <= d)
  if (!newest && !oldest) return items.map((x) => (rowKey(x) === rowKey(row) ? row : x))
  let at = -1
  for (let i = 0; i < rest.length; i++) if (rest[i].date === row.date) at = i + 1
  if (at < 0) at = rest.findIndex((x) => (newest ? x.date < row.date : x.date > row.date))
  rest.splice(at < 0 ? rest.length : at, 0, row)
  return rest
}

/** The list with a row moved as the server will put it, or null when its new place isn't among the rows shown */
function moved(items: Transaction[], t: Transaction, body: MoveBody): Transaction[] | null {
  const self = items.find((x) => rowKey(x) === rowKey(t))
  if (!self) return null
  const targetId = body.beforeId ?? body.afterId
  if (!targetId) return atDayEnd(items, { ...self, date: body.date ?? self.date })
  const rest = items.filter((x) => rowKey(x) !== rowKey(t))
  const target = rest.findIndex((x) => x.id === targetId)
  if (target < 0) return null
  rest.splice(target + (body.beforeId ? 0 : 1), 0, { ...self, date: rest[target].date })
  return rest
}

/** Saves edits from the list at once, shows each in the list before the server answers, and offers Undo */
export function useTransactionEdits() {
  const queryClient = useQueryClient()
  const toast = useToast()
  const [problem, setProblem] = useState<EditProblem | null>(null)

  const refresh = () => {
    // Categorizing a bank's charge takes it out of the Inbox and is remembered on its payee
    for (const queryKey of [['transactions'], ['reports'], ['inbox'], ['tags'], ['rules'], ledgerKeys.payees]) void queryClient.invalidateQueries({ queryKey })
  }
  // Changes the rows in every loaded list before the server answers, keeping each page its size
  const showIn = async (change: (items: Transaction[]) => Transaction[] | null) => {
    await queryClient.cancelQueries({ queryKey: ['transactions', 'search'] })
    queryClient.setQueriesData({ queryKey: ['transactions', 'search'] }, (data: unknown) => {
      if (!data || typeof data !== 'object' || !('pages' in data)) return data
      const list = data as InfiniteData<Page>
      const items = change(list.pages.flatMap((p) => p.items))
      if (!items) return data
      let start = 0
      return { ...list, pages: list.pages.map((p) => ({ ...p, items: items.slice(start, (start += p.items.length)) })) }
    })
  }
  // A row whose date changes also moves to its new day, so the list never shows one day twice
  const show = (match: (t: Transaction) => boolean, update: (t: Transaction) => Transaction) =>
    showIn((items) =>
      items.filter(match).reduce((list, x) => {
        const next = update(x)
        return next.date === x.date ? list.map((y) => (y === x ? next : y)) : atDayEnd(list, next)
      }, items),
    )
  const showMove = (t: Transaction, body: MoveBody) => showIn((items) => moved(items, t, body))
  const postMove = async (t: Transaction, body: MoveBody) => {
    await showMove(t, body)
    try {
      return checked(await api.POST('/api/transactions/{id}/move', { params: { path: { id: t.id } }, body }))
    } finally {
      refresh()
    }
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
      return checked(await api.PUT('/api/transfers/{id}', { params: { path: { id } }, body }))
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
      setProblem({ message: (error as Error).message, retry: refused ? undefined : () => void attempt(save) })
      return false
    }
  }

  /** A new payee starts with no usual category, since an edit changes only what was touched; its id is made once, so trying again can't add it twice */
  const payeeId = async (payee: { id: string | null; name: string }, id: string) => {
    if (payee.id) return payee.id
    const saved = checked(await api.POST('/api/payees', { body: { id, name: payee.name.trim(), defaultCategoryId: null } }))
    void queryClient.invalidateQueries({ queryKey: ledgerKeys.payees })
    return saved.id
  }

  /** onUndo runs as soon as Undo is tapped, before it is saved */
  const changeEntry = (t: Transaction, change: EntryChange, message: string, onUndo?: () => void) => {
    const before = entryBody(t)
    const newPayeeId = crypto.randomUUID()
    return attempt(async () => {
      const body = { ...before }
      const single = before.lines.length === 1
      if (change.lines) {
        body.amount = change.amount ?? before.amount
        body.lines = change.lines
      } else if (single && (change.amount !== undefined || change.categoryId)) {
        body.amount = change.amount ?? before.amount
        body.lines = [{ categoryId: change.categoryId ?? before.lines[0].categoryId, amount: body.amount, tagIds: before.lines[0].tagIds }]
      }
      if (change.payee) body.payeeId = await payeeId(change.payee, newPayeeId)
      if (change.accountId) body.accountId = change.accountId
      if (change.date) body.date = change.date
      if (change.notes !== undefined) body.notes = change.notes
      if (change.ignored) body.ignored = change.ignored
      await putEntry(t, body)
      toast(message, () => {
        onUndo?.()
        // Changing a payee or category also marks it reviewed, so its old status goes back too
        void attempt(async () => {
          await putEntry(t, before)
          if (t.review !== 'Reviewed') await postReview([t.id], t.review)
        })
      })
    })
  }

  const changeTransfer = (t: Transaction, change: TransferChange, message: string) =>
    attempt(async () => {
      const { undo } = await putTransfer(t, { ...transferBody(t), ...change })
      toast(message, () => void attempt(async () => void (await putTransfer(t, undo))))
    })

  const postReview = async (ids: string[], status: ReviewStatus) => {
    try {
      return checked(await api.POST('/api/transactions/review', { body: { ids, status } })).previous
    } finally {
      refresh()
    }
  }
  /** Marks transactions reviewed, unreviewed or skipped; with no message it goes along with another save */
  const review = (ids: string[], status: ReviewStatus, message?: string, onUndo?: () => void) =>
    attempt(async () => {
      const previous = await postReview(ids, status)
      if (message)
        toast(message, () => {
          onUndo?.()
          void attempt(async () => { for (const p of previous) await postReview(p.ids, p.status) })
        })
    })

  /** Adds tags to every part of these transactions; Undo takes back only what was added */
  const addTags = (ids: string[], tagIds: string[]) =>
    attempt(async () => {
      let added: components['schemas']['TagsAdded']
      try {
        added = checked(await api.POST('/api/transactions/tags', { body: { ids, tagIds } }))
      } finally {
        refresh()
      }
      toast('Added tags', () =>
        void attempt(async () => {
          try {
            checked(await api.POST('/api/transactions/tags/undo', { body: added }), true)
          } finally {
            refresh()
          }
        }),
      )
    })

  /** A drag and drop; Undo puts it back where it was, on its old day */
  const move = (t: Transaction, body: MoveBody, message: string) =>
    attempt(async () => {
      const { undo } = await postMove(t, body)
      toast(message, () => void attempt(async () => void (await postMove(t, undo))))
    })

  /** Deletes a transaction, or both sides of a transfer; Undo brings back the same one in its old place */
  const remove = (t: Transaction, label: string) =>
    attempt(async () => {
      const group = t.transferGroupId
      await showIn((items) => items.filter((x) => (group ? x.transferGroupId !== group : x.id !== t.id)))
      try {
        if (group) checked(await api.DELETE('/api/transfers/{id}', { params: { path: { id: group } } }), true)
        else checked(await api.DELETE('/api/transactions/{id}', { params: { path: { id: t.id } } }), true)
      } finally {
        refresh()
      }
      toast(`Deleted ${label}`, () =>
        void attempt(async () => {
          try {
            if (group) checked(await api.POST('/api/transfers/{id}/restore', { params: { path: { id: group } } }))
            else checked(await api.POST('/api/transactions/{id}/restore', { params: { path: { id: t.id } } }))
          } finally {
            refresh()
          }
        }),
      )
    })

  return { addTags, changeEntry, changeTransfer, move, remove, review, problem, dismiss: () => setProblem(null) }
}

export type TransactionEdits = ReturnType<typeof useTransactionEdits>
