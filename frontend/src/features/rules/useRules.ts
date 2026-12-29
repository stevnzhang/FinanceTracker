import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { checked } from '../ledger/apiResult'

export type Rule = components['schemas']['RuleResponse']
export type RuleBody = components['schemas']['RuleRequest']
export type IgnoreLevel = components['schemas']['IgnoredFrom']

export const IGNORE_LABELS: Record<IgnoreLevel, string> = { None: 'Off', Budget: 'From budget', Everything: 'From everything' }

export const NAME_LABELS: Record<components['schemas']['NameMatch'], string> = { Contains: 'Contains', Exactly: 'Is exactly' }
export const AMOUNT_LABELS: Record<components['schemas']['AmountMatch'], string> = { Equal: 'Equal to', Between: 'Between', Less: 'Less than', Greater: 'Greater than' }

export const useRules = () => useQuery({ queryKey: ['rules', 'list'], queryFn: async () => checked(await api.GET('/api/rules')) })

/** How many transactions saving would change, asked after a pause in typing; current says the answer is for what is in the form now., and nothing is asked until it is filled in */
export function useRulePreview(body: RuleBody, filled: boolean) {
  const key = JSON.stringify(body)
  const [asked, setAsked] = useState(key)
  useEffect(() => {
    const wait = setTimeout(() => setAsked(key), 250)
    return () => clearTimeout(wait)
  }, [key])
  // What was left empty stays out of the address
  const query = JSON.parse(asked, (_, value: unknown) => value ?? undefined) as RuleBody
  const preview = useQuery({
    queryKey: ['rules', 'preview', query],
    queryFn: async () => checked(await api.GET('/api/rules/preview', { params: { query } })),
    enabled: filled && asked === key,
    placeholderData: keepPreviousData,
    retry: false,
  })
  return { ...preview, current: asked === key && !preview.isFetching && !preview.isPlaceholderData }
}

export function useRuleActions() {
  const queryClient = useQueryClient()
  // A rule can change any list or total
  const after = async <T,>(change: Promise<T>) => {
    try {
      return await change
    } finally {
      void queryClient.invalidateQueries()
    }
  }
  return {
    create: (id: string, rule: RuleBody) => after(api.POST('/api/rules', { body: { id, rule } }).then((r) => checked(r))),
    update: (id: string, body: RuleBody) => after(api.PUT('/api/rules/{id}', { params: { path: { id } }, body }).then((r) => checked(r))),
    remove: (id: string) => after(api.DELETE('/api/rules/{id}', { params: { path: { id } } }).then((r) => checked(r, true))),
    restore: (id: string) => after(api.POST('/api/rules/{id}/restore', { params: { path: { id } } }).then((r) => checked(r, true))),
  }
}
