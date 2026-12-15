import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../../app/apiClient'

const SESSION = ['session'] as const

/** Whether this device is signed in and whether a password is set */
export function useSession() {
  return useQuery({
    queryKey: SESSION,
    queryFn: async () => {
      const { data, error } = await api.GET('/api/auth/session')
      if (error || !data) throw new Error('Could not reach Finance.')
      return data
    },
  })
}

/** Sign out here or on every device, clearing all cached data */
export function useSignOut(everywhere = false) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => (everywhere ? api.POST('/api/auth/sign-out-everywhere') : api.POST('/api/auth/sign-out')),
    onSuccess: () => {
      // Drop cached data, then re-check the session, which shows sign-in
      queryClient.removeQueries({ predicate: (query) => query.queryKey[0] !== SESSION[0] })
      return queryClient.invalidateQueries({ queryKey: SESSION })
    },
  })
}

export function useRefreshSession() {
  const queryClient = useQueryClient()
  return () => queryClient.invalidateQueries({ queryKey: SESSION })
}
