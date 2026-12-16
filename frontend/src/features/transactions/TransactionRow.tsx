import { CategoryIcon } from '../../design/CategoryIcon'
import { CellText } from '../../design/EditableCell'
import { Icon } from '../../design/Icon'
import { ICONS, type IconName } from '../../design/icons'
import { Money } from '../../design/Money'
import { SortHeader } from '../../design/SortHeader'
import type { Account } from '../accounts/accountTypes'
import type { Category, Payee } from '../quick-add/useQuickAddData'
import { AccountCell, AmountCell, CategoryCell, PayeeCell, TransferCell, type RowEditor } from './EditCells'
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
  /** Opening balances, adjustments and anything in an archived account can't be changed here */
  editable: boolean
  /** Divided across categories, so its category and amount aren't changed in the list */
  split: boolean
}

const iconOf = (c: Category | undefined): IconName => (c && c.icon in ICONS ? (c.icon as IconName) : 'misc')

/** What a row says: a transfer reads From → To, whichever of its two sides is shown */
function describe(t: Transaction, names: RowNames): RowText {
  const accountName = (id: string | null) => (id && names.accounts.get(id)?.name) || 'Another account'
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
      split: false,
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
    editable: !category?.role && open(t.accountId),
    split,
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

/** Desktop table row: payee with its icon and note, category, account, amount; date first when sorted by amount. With an editor, each cell changes in place */
export function TransactionTableRow({ transaction: t, names, accountChosen, date, editor }: RowProps & { date?: string; editor?: RowEditor }) {
  const text = describe(t, names)
  const edit = text.editable ? editor : undefined
  const amount = <Amount transaction={t} text={text} accountChosen={accountChosen} />
  const payeeLook = text.payeeQuiet ? 'text-text-muted' : 'font-medium'
  return (
    <div className={`grid h-12 items-center gap-x-1 rounded-md pr-3 hover:bg-surface-hover ${date ? 'grid-cols-transactions-dated' : 'grid-cols-transactions'}`}>
      {date && <span className="pl-3 text-label whitespace-nowrap text-text-muted">{date}</span>}
      <span className="flex min-w-0 items-center gap-2.5 pl-3">
        <CategoryIcon icon={text.icon} kind={text.kind} size="row" />
        {edit && !text.transfer ? (
          <PayeeCell transaction={t} editor={edit} label={text.payee} className={payeeLook} />
        ) : (
          <CellText className={payeeLook}>{text.payee}</CellText>
        )}
        {t.notes && (
          <span role="img" aria-label={`Note: ${t.notes}`} title={t.notes} className="flex size-7 shrink-0 items-center justify-center text-text-muted">
            <Icon name="note" size={16} />
          </span>
        )}
      </span>
      {edit && !text.transfer && !text.split ? (
        <CategoryCell transaction={t} editor={edit} label={text.category} />
      ) : (
        <CellText className={text.transfer ? 'text-text-muted' : ''}>{text.category}</CellText>
      )}
      {edit ? (
        text.transfer ? (
          <TransferCell transaction={t} editor={edit} label={text.account} />
        ) : (
          <AccountCell transaction={t} editor={edit} label={text.account} />
        )
      ) : (
        <CellText className="text-label text-text-secondary">{text.account}</CellText>
      )}
      {edit && !text.split ? (
        <AmountCell transaction={t} editor={edit}>
          {amount}
        </AmountCell>
      ) : (
        <CellText align="end">{amount}</CellText>
      )}
    </div>
  )
}

/** Phone list row: icon, payee over category and account, amount; the date leads the second line when sorted by amount. A row that can be changed opens with a tap and ends in › */
export function TransactionListRow({ transaction: t, names, accountChosen, date, onOpen }: RowProps & { date?: string; onOpen?: (t: Transaction) => void }) {
  const text = describe(t, names)
  const opens = !!onOpen && text.editable
  const look = 'flex min-h-17 w-full items-center gap-3 border-b border-divider px-3.5 py-2.5 text-left last:border-0'
  const content = (
    <>
      <CategoryIcon icon={text.icon} kind={text.kind} />
      <span className="flex min-w-0 flex-1 flex-col gap-0.5">
        <span className={'truncate ' + (text.payeeQuiet ? 'text-text-muted' : 'font-medium')}>{text.payee}</span>
        <span className="truncate text-caption text-text-muted">
          {date && `${date} · `}
          {text.transfer ? text.account : `${text.category} · ${text.account}`}
        </span>
      </span>
      <Amount transaction={t} text={text} accountChosen={accountChosen} />
      {/* Rows that can't open keep the space, so amounts stay lined up */}
      {onOpen && (
        <span aria-hidden="true" className={'-ml-1 text-title text-chevron ' + (opens ? '' : 'invisible')}>
          ›
        </span>
      )}
    </>
  )
  if (!opens) return <div className={look}>{content}</div>
  return (
    <button type="button" onClick={() => onOpen?.(t)} className={look + ' cursor-pointer'}>
      {content}
    </button>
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
      <span className="pl-16">Payee</span>
      <span className="pl-2.5">Category</span>
      <span className="pl-2.5">Account</span>
      <span className="flex justify-end">
        <SortHeader label="Amount" direction={amountSort} title={amountSort ? SORT_TITLES[amountSort] : 'Sort by amount'} onClick={onSortAmount} />
      </span>
    </div>
  )
}
