import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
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

/** How many transactions wait, for the badge on the Inbox place */
export function useInboxCount() {
  return useQuery({
    queryKey: inboxKeys.count,
    queryFn: async () => checked(await api.GET('/api/inbox/count')).count,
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

const reason = (error: unknown) => (error instanceof RefusedError ? error.message : 'Could not reach Finance.')

/** Confirm, keep, remove, merge and keep separate; each takes its row out at once, refreshes what it changes and offers Undo */
export function useInboxActions() {
  const queryClient = useQueryClient()
  const toast = useToast()
  const [problem, setProblem] = useState<EditProblem | null>(null)

  // Confirmed transactions now count everywhere, and new payees join the list
  const refresh = () =>
    Promise.all(
      [inboxKeys.all, ['transactions'], ['balances'], ledgerKeys.accounts, ledgerKeys.payees].map((queryKey) =>
        queryClient.invalidateQueries({ queryKey }),
      ),
    )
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
      setProblem({ message: reason(error), retry: error instanceof RefusedError ? undefined : () => void attempt(save) })
      return false
    }
  }

  const path = (transactionId: string) => ({ params: { path: { transactionId } } })

  /** Confirms the lines with the payee and category each carries; Undo puts them back in the Inbox */
  const confirm = (lines: ConfirmLine[], message: string) =>
    attempt(async () => {
      hide(lines.map((l) => l.transactionId))
      const receipt = checked(await api.POST('/api/inbox/confirm', { body: { items: lines } }))
      await refresh()
      toast(message, () =>
        void attempt(async () => {
          checked(await api.POST('/api/inbox/confirm/undo', { body: receipt }), true)
          await refresh()
        }),
      )
    })

  /** Keeps a possible duplicate as its own transaction; it stays in the Inbox, in whichever section fits */
  const keep = (transactionId: string, message: string) =>
    attempt(async () => {
      checked(await api.POST('/api/inbox/{transactionId}/keep', path(transactionId)), true)
      await refresh()
      toast(message, () =>
        void attempt(async () => {
          checked(await api.POST('/api/inbox/{transactionId}/keep/undo', path(transactionId)), true)
          await refresh()
        }),
      )
    })

  /** Removes a possible duplicate; Undo brings it back */
  const remove = (transactionId: string, message: string) =>
    attempt(async () => {
      hide([transactionId])
      const { removedAt } = checked(await api.POST('/api/inbox/{transactionId}/remove', path(transactionId)))
      await refresh()
      toast(message, () =>
        void attempt(async () => {
          checked(await api.POST('/api/inbox/{transactionId}/remove/undo', { ...path(transactionId), body: { removedAt } }), true)
          await refresh()
        }),
      )
    })

  /** Merges a waiting import into one of your entries; Undo puts both back */
  const merge = (transactionId: string, entryId: string, message: string) =>
    attempt(async () => {
      hide([transactionId])
      const receipt = checked(await api.POST('/api/inbox/{transactionId}/merge', { ...path(transactionId), body: { entryId } }))
      await refresh()
      toast(message, () =>
        void attempt(async () => {
          checked(await api.POST('/api/inbox/{transactionId}/merge/undo', { ...path(transactionId), body: receipt }), true)
          await refresh()
        }),
      )
    })

  /** Keeps a waiting import apart from your entries so it stops asking; Undo asks again */
  const separate = (transactionId: string, message: string) =>
    attempt(async () => {
      checked(await api.POST('/api/inbox/{transactionId}/separate', path(transactionId)), true)
      await refresh()
      toast(message, () =>
        void attempt(async () => {
          checked(await api.POST('/api/inbox/{transactionId}/separate/undo', path(transactionId)), true)
          await refresh()
        }),
      )
    })

  return { confirm, keep, remove, merge, separate, problem, dismiss: () => setProblem(null) }
}
