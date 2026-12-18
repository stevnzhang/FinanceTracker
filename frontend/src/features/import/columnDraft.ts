import type { ColumnRole, PreviewFile } from './useImport'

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

/** One each of Date, Description and Amount, and at most one Category */
export function isComplete(roles: ColumnRole[]): boolean {
  const count = (role: ColumnRole) => roles.filter((r) => r === role).length
  return count('Date') === 1 && count('Description') === 1 && count('Amount') === 1 && count('Category') <= 1
}
