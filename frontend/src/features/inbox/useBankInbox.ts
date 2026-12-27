import { useQuery } from '@tanstack/react-query'
import { api } from '../../app/apiClient'
import { checked } from '../ledger/apiResult'

/** What a connected bank adds to the Inbox; under the Inbox's key, so it reloads whenever the Inbox does */
export const useBankInbox = () =>
  useQuery({ queryKey: ['inbox', 'bank'], queryFn: async () => checked(await api.GET('/api/bank-connections/inbox')) })
