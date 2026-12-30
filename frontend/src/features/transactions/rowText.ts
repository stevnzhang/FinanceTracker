import { iconKind } from '../ledger/iconKind'
import { iconOf, type IconName } from '../../design/icons'
import { formatMoney, moneyText } from '../../design/moneyText'
import type { Account } from '../accounts/accountTypes'
import type { Category, Payee } from '../quick-add/useQuickAddData'
import type { Transaction } from './useTransactions'

/** Names of everything a row refers to, by id */
export type RowNames = {
  accounts: Map<string, Account>
  categories: Map<string, Category>
  payees: Map<string, Payee>
}

export type RowText = {
  payee: string
  /** Transfers and rows with no payee show their payee text quietly */
  payeeQuiet: boolean
  category: string
  icon: IconName
  kind: 'expense' | 'income' | 'transfer'
  account: string
  transfer: boolean
  /** Transfers, opening balances and adjustments are neither spending nor income, so their amounts are neutral */
  neutral: boolean
  /** Opening balances, adjustments and anything in an archived account can't be changed here */
  editable: boolean
  /** A connected bank's own charge: its amount and date can't be changed */
  locked: boolean
  /** Divided across categories, so its category and amount aren't changed in the list */
  split: boolean
  /** A split's parts, such as "Groceries $50.00, Shopping $30.00" */
  parts?: string
}

/** What a row says: a transfer reads From → To, whichever of its two sides is shown */
export function describe(t: Transaction, names: RowNames): RowText {
  const accountName = (id: string | null) => (id && names.accounts.get(id)?.label) || 'Another account'
  const locked = t.bankName != null
  const open = (id: string | null) => !id || !names.accounts.get(id)?.archived
  if (t.transferGroupId) {
    const [from, to] = t.amount < 0 ? [t.accountId, t.transferAccountId] : [t.transferAccountId, t.accountId]
    return {
      payee: 'Transfer',
      payeeQuiet: true,
      category: 'Transfer',
      icon: 'transfer',
      kind: 'transfer',
      account: `${accountName(from)} → ${accountName(to)}`,
      transfer: true,
      neutral: true,
      editable: open(from) && open(to),
      locked,
      split: false,
    }
  }
  const split = t.lines.length > 1
  const category = split ? undefined : names.categories.get(t.lines[0]?.categoryId ?? '')
  const payee = t.payeeId ? names.payees.get(t.payeeId)?.name : undefined
  // Opening balances and adjustments have no payee, so they show what they are instead
  const fallback = category?.role ? category.name : t.bankName || 'No payee'
  return {
    payee: payee ?? fallback,
    payeeQuiet: !payee,
    category: split ? 'Split' : (category?.name ?? 'Uncategorized'),
    icon: iconOf(category),
    kind: category?.role ? 'expense' : iconKind(category),
    account: accountName(t.accountId),
    transfer: false,
    neutral: !!category?.role || category?.kind === 'Transfer',
    editable: !category?.role && open(t.accountId),
    locked,
    split,
    parts: split
      ? t.lines
          .map((l) => {
            const name = names.categories.get(l.categoryId ?? '')?.name ?? 'Uncategorized'
            return `${name} ${l.amount * t.amount < 0 ? moneyText(l.amount, { signed: true }) : formatMoney(l.amount)}`
          })
          .join(', ')
      : undefined,
  }
}

/** A transaction's tags, those of every part of a split */
export const tagsOf = (t: Transaction) => [...new Set(t.lines.flatMap((l) => l.tagIds))]

/** A new rule starts from the charge's name, amount, account, category and tags */
export const ruleFrom = (t: Transaction, names: RowNames) => ({
  keyword: (t.payeeId && names.payees.get(t.payeeId)?.name) || t.bankName || '',
  amount: Math.abs(t.amount),
  accountId: t.accountId,
  categoryId: t.lines.length === 1 ? t.lines[0].categoryId : null,
  tagIds: t.lines.length === 1 ? t.lines[0].tagIds : [],
})

/** What the list says a row is, for messages such as "Moved Bistro" */
export const rowLabel = (t: Transaction, names: RowNames) => describe(t, names).payee

/** Whether a row can be changed or moved: not an opening balance, an adjustment or in an archived account */
export const canChange = (t: Transaction, names: RowNames) => describe(t, names).editable
