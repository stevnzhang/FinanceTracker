import type { ColumnRole, FileMapping, PreviewFile } from './useImport'

/** What is chosen so far for the file whose columns are being matched */
export type ColumnDraft = { accountId: string; roles: ColumnRole[]; purchasesPositive: boolean; save: boolean }

/** Where the matching starts: the server's guess, and the account it already knows, if any */
export function startingDraft(file: PreviewFile): ColumnDraft {
  const guess = file.columns?.mapping
  return {
    accountId: file.accountId ?? '',
    roles: guess?.roles ?? [],
    purchasesPositive: guess?.purchasesPositive ?? false,
    save: true,
  }
}

/** A file ready for one account sent to another with the same columns, remembered for that account too so the next such file asks */
export function inAccount(file: PreviewFile, accountId: string, mappings: FileMapping[]): FileMapping[] {
  if (!file.columns) return mappings
  const chosen = mappings.find((m) => m.fileName === file.fileName)
  return withMapping(mappings, { fileName: file.fileName, accountId, saveFormat: chosen?.saveFormat ?? true, ...file.columns.mapping })
}

/** The choices with this file's replaced */
export const withMapping = (mappings: FileMapping[], mapping: FileMapping) => [...mappings.filter((m) => m.fileName !== mapping.fileName), mapping]

/** A name two of the files share; choices are kept by name, so such files can't be imported together */
export function sharedName(files: { name: string }[]): string | undefined {
  const names = files.map((f) => f.name.toLowerCase())
  return files.find((_, i) => names.indexOf(names[i]) < i)?.name
}

/** One each of Date, Description and Amount, and at most one Category */
export function isComplete(roles: ColumnRole[]): boolean {
  const count = (role: ColumnRole) => roles.filter((r) => r === role).length
  return count('Date') === 1 && count('Description') === 1 && count('Amount') === 1 && count('Category') <= 1
}
