import { CategoryIcon } from '../../design/CategoryIcon'
import { Icon } from '../../design/Icon'
import { ICONS, type IconName } from '../../design/icons'
import { Money } from '../../design/Money'
import { SortHeader } from '../../design/SortHeader'
import type { Account } from '../accounts/accountTypes'
import type { Category, Payee } from '../quick-add/useQuickAddData'
import type { Transaction } from './useTransactions'

/** Names of everything a row refers to, by id */
export type RowNames = {
  accounts: Map<string, Account>
  categories: Map<string, Category>
  payees: Map<string, Payee>
}

type RowText = {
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
}

const iconOf = (c: Category | undefined): IconName => (c && c.icon in ICONS ? (c.icon as IconName) : 'misc')

/** What a row says: a transfer reads From → To, whichever of its two sides is shown */
function describe(t: Transaction, names: RowNames): RowText {
  const accountName = (id: string | null) => (id && names.accounts.get(id)?.name) || 'Another account'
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
    }
  }
  const split = t.lines.length > 1
  const category = split ? undefined : names.categories.get(t.lines[0]?.categoryId ?? '')
  const payee = t.payeeId ? names.payees.get(t.payeeId)?.name : undefined
  // Opening balances and adjustments have no payee, so they show what they are instead
  const fallback = category?.role ? category.name : 'No payee'
  return {
    payee: payee ?? fallback,
    payeeQuiet: !payee,
    category: split ? 'Split' : (category?.name ?? 'Uncategorized'),
    icon: iconOf(category),
    kind: category?.kind === 'Income' ? 'income' : 'expense',
    account: accountName(t.accountId),
    transfer: false,
    neutral: !!category?.role,
  }
}

type RowProps = {
  transaction: Transaction
  names: RowNames
  /** With an account chosen, a transfer is signed from that account's side */
  accountChosen: boolean
}

/** The amount: a transfer is neutral, and unsigned when it is shown once between two accounts */
function Amount({ transaction: t, text, accountChosen }: { transaction: Transaction; text: RowText; accountChosen: boolean }) {
  if (text.transfer && !accountChosen) return <Money amount={Math.abs(t.amount)} transfer className="font-medium" />
  return <Money amount={t.amount} signed transfer={text.neutral} className="font-semibold" />
}

/** Desktop table row: payee with its icon and note, category, account, amount; date first when sorted by amount */
export function TransactionTableRow({ transaction: t, names, accountChosen, date }: RowProps & { date?: string }) {
  const text = describe(t, names)
  return (
    <div className={`grid h-12 items-center gap-x-1 rounded-md pr-3 hover:bg-surface-hover ${date ? 'grid-cols-transactions-dated' : 'grid-cols-transactions'}`}>
      {date && <span className="pl-3 text-label whitespace-nowrap text-text-muted">{date}</span>}
      <span className="flex min-w-0 items-center gap-2 pl-3">
        <CategoryIcon icon={text.icon} kind={text.kind} size="row" />
        <span className={'truncate pl-1 ' + (text.payeeQuiet ? 'text-text-muted' : 'font-medium')}>{text.payee}</span>
        {t.notes && (
          <span role="img" aria-label={`Note: ${t.notes}`} title={t.notes} className="flex size-7 shrink-0 items-center justify-center text-text-muted">
            <Icon name="note" size={16} />
          </span>
        )}
      </span>
      <span className={'truncate pl-2.5 ' + (text.transfer ? 'text-text-muted' : '')}>{text.category}</span>
      <span className="truncate pl-2.5 text-label text-text-secondary">{text.account}</span>
      <span className="pr-2.5 text-right">
        <Amount transaction={t} text={text} accountChosen={accountChosen} />
      </span>
    </div>
  )
}

/** Phone list row: icon, payee over category and account, amount; the date leads the second line when sorted by amount */
export function TransactionListRow({ transaction: t, names, accountChosen, date }: RowProps & { date?: string }) {
  const text = describe(t, names)
  return (
    <div className="flex min-h-17 items-center gap-3 border-b border-divider px-3.5 py-2.5 last:border-0">
      <CategoryIcon icon={text.icon} kind={text.kind} />
      <span className="flex min-w-0 flex-1 flex-col gap-0.5">
        <span className={'truncate ' + (text.payeeQuiet ? 'text-text-muted' : 'font-medium')}>{text.payee}</span>
        <span className="truncate text-caption text-text-muted">
          {date && `${date} · `}
          {text.transfer ? text.account : `${text.category} · ${text.account}`}
        </span>
      </span>
      <Amount transaction={t} text={text} accountChosen={accountChosen} />
    </div>
  )
}

type HeaderProps = {
  /** desc is High to Low, asc Low to High */
  amountSort: 'desc' | 'asc' | null
  onSortAmount: () => void
}

const SORT_TITLES = { desc: 'Amount: High to Low', asc: 'Amount: Low to High' } as const

/** The desktop table's column names; Amount sorts, and a Date column appears while it does */
export function TransactionTableHeader({ amountSort, onSortAmount }: HeaderProps) {
  return (
    <div
      className={`sticky top-0 z-1 grid h-10 items-center gap-x-1 rounded-t-lg border-b border-border bg-surface pr-5 pl-2 text-caption font-semibold text-text-muted ${amountSort ? 'grid-cols-transactions-dated' : 'grid-cols-transactions'}`}
    >
      {amountSort && <span className="pl-3">Date</span>}
      <span className="pl-14">Payee</span>
      <span className="pl-2.5">Category</span>
      <span className="pl-2.5">Account</span>
      <span className="flex justify-end">
        <SortHeader label="Amount" direction={amountSort} title={amountSort ? SORT_TITLES[amountSort] : 'Sort by amount'} onClick={onSortAmount} />
      </span>
    </div>
  )
}
