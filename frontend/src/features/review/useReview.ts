import { useQuery } from '@tanstack/react-query'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { checked } from '../ledger/apiResult'

export type NoteworthyReason = components['schemas']['NoteworthyReason']

// Enough cards ahead for fast swiping; the list is fetched again after each one
const AHEAD = 20

/** The last two weeks' charges worth a look, and how many transactions of any age are unreviewed */
export function useNoteworthy(today: string, enabled = true) {
  return useQuery({
    queryKey: ['transactions', 'noteworthy', today],
    queryFn: async () => checked(await api.GET('/api/transactions/noteworthy', { params: { query: { today } } })),
    enabled,
  })
}

/** The next unreviewed transactions, newest first */
export function useUnreviewed(enabled: boolean) {
  return useQuery({
    queryKey: ['transactions', 'unreviewed'],
    queryFn: async () => checked(await api.GET('/api/transactions/search', { params: { query: { review: 'Unreviewed', limit: AHEAD } } })).items,
    enabled,
  })
}
