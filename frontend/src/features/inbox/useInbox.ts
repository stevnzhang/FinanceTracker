import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { useToast } from '../../design/useToast'
import { checked, RefusedError } from '../ledger/apiResult'
import { ledgerKeys } from '../ledger/useLedger'
import type { EditProblem } from '../transactions/useTransactionEdits'

export type InboxResponse = components['schemas']['InboxResponse']
export type InboxItem = components['schemas']['InboxItem']
export type InboxDuplicate = components['schemas']['InboxDuplicate']
export type InboxMerge = components['schemas']['InboxMerge']
export type YourEntry = components['schemas']['YourEntry']
export type ConfirmLine = components['schemas']['ConfirmItem']

export const inboxKeys = {
  all: ['inbox'] as const,
  list: ['inbox', 'list'] as const,
  count: ['inbox', 'count'] as const,
}

/** Everything waiting for review, in its three sections */
export function useInbox() {
  return useQuery({
    queryKey: inboxKeys.list,
    queryFn: async () => checked(await api.GET('/api/inbox')),
  })
}

/** How many transactions wait, for the badge on the Inbox place, or only those between two days */
export function useInboxCount(range: { from?: string; to?: string } = {}) {
  return useQuery({
    queryKey: [...inboxKeys.count, range],
    queryFn: async () => checked(await api.GET('/api/inbox/count', { params: { query: range } })).count,
    placeholderData: keepPreviousData,
  })
}

/** What the bank said about a transaction made from an import, or null for one that wasn't */
export function useBankRecord(transactionId: string) {
  return useQuery({
    queryKey: ['transactions', 'bank-record', transactionId],
    queryFn: async () => {
      const result = await api.GET('/api/transactions/{transactionId}/bank-record', { params: { path: { transactionId } } })
      if (result.response.status === 404) return null
      return checked(result)
    },
  })
}

// A second click this soon after the first is a double click, and lands on the row that moved up into its place
const DOUBLE_CLICK_MS = 500

/** Confirm, keep, remove, merge and keep separate; each takes its row out at once, refreshes what it changes and offers Undo; rowButtons: each row has its own buttons, as on desktop, so a double click must not act on the next row */
export function useInboxActions(rowButtons = false) {
  const queryClient = useQueryClient()
  const toast = useToast()
  const [problem, setProblem] = useState<EditProblem | null>(null)

  const saving = useRef(new Set<string>())
  const lastAct = useRef(-DOUBLE_CLICK_MS)

  // Confirmed transactions now count everywhere, and new payees join the list; while a row is still being saved
  // the server would send it back, so the last save to finish refreshes for all of them
  const refresh = async () => {
    if (saving.current.size > 0) return
    await Promise.all(
      [inboxKeys.all, ['transactions'], ['reports'], ledgerKeys.accounts, ledgerKeys.payees].map((queryKey) =>
        queryClient.invalidateQueries({ queryKey }),
      ),
    )
  }
  const hide = (ids: string[]) =>
    queryClient.setQueryData<InboxResponse>(inboxKeys.list, (data) => {
      if (!data) return data
      const gone = new Set(ids)
      return {
        ...data,
        needsYou: data.needsYou.filter((i) => !gone.has(i.transactionId)),
        duplicates: data.duplicates.filter((i) => !gone.has(i.transactionId)),
        merges: data.merges.filter((i) => !gone.has(i.transactionId)),
        looksRight: data.looksRight.filter((i) => !gone.has(i.transactionId)),
      }
    })

  // Runs a call; on failure the list goes back to what the server has and the reason shows
  const attempt = async (save: () => Promise<void>): Promise<boolean> => {
    try {
      await save()
      setProblem(null)
      return true
    } catch (error) {
      await refresh()
      setProblem({ message: (error as Error).message, retry: error instanceof RefusedError ? undefined : () => void attempt(save) })
      return false
    }
  }

  /** Takes the rows out, saves, and offers Undo; a second tap on a row still being saved does nothing */
  const act = async <T,>(ids: string[], save: () => Promise<T>, message: string, undo: (saved: T) => Promise<unknown>) => {
    if (ids.some((id) => saving.current.has(id))) return
    const now = performance.now()
    if (rowButtons && now - lastAct.current < DOUBLE_CLICK_MS) return
    lastAct.current = now
    await attempt(async () => {
      ids.forEach((id) => saving.current.add(id))
      let saved: T
      try {
        // A reload already running would bring the rows back
        await queryClient.cancelQueries({ queryKey: inboxKeys.list })
        hide(ids)
        saved = await save()
      } finally {
        ids.forEach((id) => saving.current.delete(id))
      }
      // Shown before the reload, which takes a while with many rows waiting
      toast(message, () =>
        void attempt(async () => {
          await undo(saved)
          await refresh()
        }),
      )
      await refresh()
    })
  }

  const path = (transactionId: string) => ({ params: { path: { transactionId } } })

  /** Confirms the lines with the payee and category each carries; Undo puts them back in the Inbox */
  const confirm = (lines: ConfirmLine[], message: string) =>
    act(
      lines.map((l) => l.transactionId),
      async () => checked(await api.POST('/api/inbox/confirm', { body: { items: lines } })),
      message,
      async (receipt) => checked(await api.POST('/api/inbox/confirm/undo', { body: receipt }), true),
    )

  /** Keeps a possible duplicate as its own transaction; it stays in the Inbox, in whichever section fits */
  const keep = (id: string, message: string) =>
    act(
      [id],
      async () => checked(await api.POST('/api/inbox/{transactionId}/keep', path(id)), true),
      message,
      async () => checked(await api.POST('/api/inbox/{transactionId}/keep/undo', path(id)), true),
    )

  /** Removes a possible duplicate; Undo brings it back */
  const remove = (id: string, message: string) =>
    act(
      [id],
      async () => checked(await api.POST('/api/inbox/{transactionId}/remove', path(id))),
      message,
      async ({ removedAt }) => checked(await api.POST('/api/inbox/{transactionId}/remove/undo', { ...path(id), body: { removedAt } }), true),
    )

  /** Merges a waiting import into one of your entries; Undo puts both back */
  const merge = (id: string, entryId: string, message: string) =>
    act(
      [id],
      async () => checked(await api.POST('/api/inbox/{transactionId}/merge', { ...path(id), body: { entryId } })),
      message,
      async (receipt) => checked(await api.POST('/api/inbox/{transactionId}/merge/undo', { ...path(id), body: receipt }), true),
    )

  /** Keeps a waiting import apart from your entries so it stops asking; Undo asks again */
  const separate = (id: string, message: string) =>
    act(
      [id],
      async () => checked(await api.POST('/api/inbox/{transactionId}/separate', path(id)), true),
      message,
      async () => checked(await api.POST('/api/inbox/{transactionId}/separate/undo', path(id)), true),
    )

  return { confirm, keep, remove, merge, separate, problem, dismiss: () => setProblem(null) }
}
