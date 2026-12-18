import { useQuery, useQueryClient } from '@tanstack/react-query'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { checked } from '../ledger/apiResult'
import { ledgerKeys } from '../ledger/useLedger'

export type Preview = components['schemas']['PreviewResponse']
export type PreviewFile = components['schemas']['PreviewFile']
export type ImportResult = components['schemas']['ImportResponse']
export type ColumnRole = components['schemas']['ColumnRole']

/** How one file's columns are read, as the server expects it */
export type FileMapping = {
  fileName: string
  accountId: string
  roles: ColumnRole[]
  purchasesPositive: boolean
  dateLayout: string
  saveFormat: boolean
}

export const importKeys = {
  formats: ['import-formats'] as const,
  ofAccount: (accountId: string) => ['imports', accountId] as const,
}

/** The files and the columns chosen so far, as the multipart form both import calls take */
function form(files: File[], mappings: FileMapping[]): FormData {
  const data = new FormData()
  files.forEach((f) => data.append('files', f))
  if (mappings.length > 0) data.append('mappings', JSON.stringify(mappings))
  return data
}

/** The account's imports that are still in place, newest first */
export function useAccountImports(accountId: string) {
  return useQuery({
    queryKey: importKeys.ofAccount(accountId),
    queryFn: async () => checked(await api.GET('/api/accounts/{accountId}/imports', { params: { path: { accountId } } })),
  })
}

/** The accounts whose CSV columns are remembered */
export function useImportFormats() {
  return useQuery({
    queryKey: importKeys.formats,
    queryFn: async () => checked(await api.GET('/api/import-formats')),
  })
}

/** Importing, and undoing it; each refreshes what it changes */
export function useImportActions() {
  const queryClient = useQueryClient()
  const refresh = () =>
    Promise.all(
      [ledgerKeys.accounts, ['balances'], ['transactions'], ['imports'], ['inbox'], importKeys.formats].map((queryKey) =>
        queryClient.invalidateQueries({ queryKey }),
      ),
    )

  return {
    preview: async (files: File[], mappings: FileMapping[]) =>
      checked(await api.POST('/api/imports/preview', { body: {}, bodySerializer: () => form(files, mappings) })),
    start: async (files: File[], mappings: FileMapping[]) => {
      const result = checked(await api.POST('/api/imports', { body: {}, bodySerializer: () => form(files, mappings) }))
      await refresh()
      return result
    },
    undo: async (id: string) => {
      checked(await api.POST('/api/imports/{id}/undo', { params: { path: { id } } }), true)
      await refresh()
    },
    restore: async (id: string) => {
      checked(await api.POST('/api/imports/{id}/restore', { params: { path: { id } } }), true)
      await refresh()
    },
    forgetFormat: async (accountId: string) => {
      checked(await api.DELETE('/api/accounts/{accountId}/import-format', { params: { path: { accountId } } }), true)
      await refresh()
    },
    restoreFormat: async (accountId: string) => {
      checked(await api.POST('/api/accounts/{accountId}/import-format/restore', { params: { path: { accountId } } }), true)
      await refresh()
    },
  }
}
