import { useQueryClient } from '@tanstack/react-query'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { checked } from '../ledger/apiResult'

export type Payee = components['schemas']['PayeeResponse']

/** Changes to payees; each refreshes everything, since their names show up on every screen */
export function usePayeeActions() {
  const queryClient = useQueryClient()
  const refresh = () => queryClient.invalidateQueries()
  const path = (id: string) => ({ params: { path: { id } } })

  return {
    /** Saves the payee with the patch applied; update(p, {}) puts back a snapshot, which is how Undo works */
    update: async (p: Payee, patch: Partial<Pick<Payee, 'name' | 'defaultCategoryId'>>) => {
      const body = { name: p.name, defaultCategoryId: p.defaultCategoryId, ...patch }
      checked(await api.PUT('/api/payees/{id}', { ...path(p.id), body }))
      await refresh()
    },
    archive: async (id: string) => {
      checked(await api.POST('/api/payees/{id}/archive', path(id)))
      await refresh()
    },
    restore: async (id: string) => {
      checked(await api.POST('/api/payees/{id}/restore', path(id)))
      await refresh()
    },
    merge: async (id: string, intoId: string) => {
      checked(await api.POST('/api/payees/{id}/merge', { ...path(id), body: { intoId } }))
      await refresh()
    },
  }
}
