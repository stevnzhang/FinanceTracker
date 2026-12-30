import { useQuery, useQueryClient } from '@tanstack/react-query'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { SLICES } from '../../design/slices'
import { checked } from '../ledger/apiResult'

export type Tag = components['schemas']['TagResponse']

export const useTags = () => useQuery({ queryKey: ['tags'], queryFn: async () => checked(await api.GET('/api/tags')) })

/** The tags behind these ids, in their order; a deleted tag's id is skipped */
export function useTagged(ids: readonly string[]): Tag[] {
  const tags = useTags().data ?? []
  return ids.flatMap((id) => tags.find((t) => t.id === id) ?? [])
}

export const tagColor = (color: number) => SLICES[(color - 1) % SLICES.length].fill

export const sameTags = (a: readonly string[] = [], b: readonly string[] = []) => a.length === b.length && a.every((id) => b.includes(id))

/** The first color no tag has, then round again */
export const nextColor = (tags: Tag[]) => SLICES.findIndex((_, i) => tags.every((t) => t.color !== i + 1)) + 1 || (tags.length % SLICES.length) + 1

export function useTagActions() {
  const queryClient = useQueryClient()
  // Tags show on lists, rules and reports, so everything is asked again
  const refresh = () => queryClient.invalidateQueries()
  const path = (id: string) => ({ params: { path: { id } } })

  return {
    create: async (id: string, name: string, color: number) => {
      const tag = checked(await api.POST('/api/tags', { body: { id, name, color } }))
      await refresh()
      return tag
    },
    update: async (id: string, name: string, color: number) => {
      checked(await api.PUT('/api/tags/{id}', { ...path(id), body: { name, color } }))
      await refresh()
    },
    remove: async (id: string) => {
      checked(await api.DELETE('/api/tags/{id}', path(id)), true)
      await refresh()
    },
    restore: async (id: string) => {
      checked(await api.POST('/api/tags/{id}/restore', path(id)), true)
      await refresh()
    },
  }
}
