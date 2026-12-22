import { useState } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { checked } from '../ledger/apiResult'

export type Category = components['schemas']['CategoryResponse']
type UpdateCategory = components['schemas']['UpdateCategoryRequest']

/** Income and spending categories you made or were given; built-in ones are hidden here */
export const isManaged = (c: Category) => c.role === null && (c.kind === 'Expense' || c.kind === 'Income')

/** Changes to categories; each refreshes everything, since names and payees show up on every screen */
export function useCategoryActions() {
  const queryClient = useQueryClient()
  const refresh = () => queryClient.invalidateQueries()
  const path = (id: string) => ({ params: { path: { id } } })

  return {
    create: async (name: string, icon: string, kind: 'Expense' | 'Income') => {
      checked(await api.POST('/api/categories', { body: { id: crypto.randomUUID(), name, icon, kind, isFixed: false } }))
      await refresh()
    },
    /** Saves the category with the patch applied; update(c, {}) puts back a snapshot, which is how Undo works */
    update: async (c: Category, patch: Partial<UpdateCategory>) => {
      const body = { name: c.name, icon: c.icon, kind: c.kind, isFixed: c.isFixed, ...patch }
      checked(await api.PUT('/api/categories/{id}', { ...path(c.id), body }))
      await refresh()
    },
    archive: async (id: string) => {
      checked(await api.POST('/api/categories/{id}/archive', path(id)))
      await refresh()
    },
    restore: async (id: string) => {
      checked(await api.POST('/api/categories/{id}/restore', path(id)))
      await refresh()
    },
    merge: async (id: string, intoId: string) => {
      checked(await api.POST('/api/categories/{id}/merge', { ...path(id), body: { intoId } }))
      await refresh()
    },
  }
}

/** Runs a change from inside a dialog, keeping its error and whether it is still running there, where you can see them */
export function useAttempt() {
  const [problem, setProblem] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const attempt = async (change: () => Promise<void>) => {
    setBusy(true)
    setProblem(null)
    try {
      await change()
      return true
    } catch (error) {
      setProblem((error as Error).message)
      return false
    } finally {
      setBusy(false)
    }
  }
  return { attempt, problem, busy }
}

/** "24 this year", or "None this year" */
export const usage = (c: Category) => `${c.usedThisYear || 'None'} this year`
