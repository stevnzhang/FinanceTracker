import type { HTMLAttributes, KeyboardEvent, PointerEvent } from 'react'
import { Button } from '../../design/Button'
import { Checkbox } from '../../design/Checkbox'
import { CategoryIcon } from '../../design/CategoryIcon'
import { CellButton, CellText } from '../../design/EditableCell'
import { Icon } from '../../design/Icon'
import { Money } from '../../design/Money'
import { moneyText } from '../../design/moneyText'
import { SortHeader } from '../../design/SortHeader'
import { AccountCell, AmountCell, CategoryCell, DateCell, PayeeCell, TransferCell, type RowEditor } from './EditCells'
import { describe, tagsOf, type RowNames, type RowText } from './rowText'
import { TagChip, TagDots } from '../tags/TagChip'
import { useTagged } from '../tags/useTags'
import { IGNORE_LABELS } from '../rules/useRules'
import type { Transaction } from './useTransactions'

export type { RowNames } from './rowText'

type RowProps = {
  transaction: Transaction
  names: RowNames
  /** With an account chosen, a transfer is signed from that account's side */
  accountChosen: boolean
  /** Marks the row for dragging, so a drop can tell which row it lands before */
  dragKey?: string
  /** Picked up and following the pointer, or being moved from the keyboard */
  lifted?: boolean
  /** Held by the pointer, so it stays in the page but out of sight */
  hidden?: boolean
}

/** The desktop handle that picks a row up */
export type GripHandlers = {
  onPointerDown: (e: PointerEvent<HTMLElement>) => void
  onKeyDown: (e: KeyboardEvent<HTMLElement>) => void
}

/** Phone press and hold, spread on the row */
export type PressHandlers = Pick<HTMLAttributes<HTMLElement>, 'onPointerDown' | 'onClickCapture' | 'onContextMenu'>

/** The amount: a transfer is neutral, and unsigned when it is shown once between two accounts */
function Amount({ transaction: t, text, accountChosen }: { transaction: Transaction; text: RowText; accountChosen: boolean }) {
  if (text.transfer && !accountChosen) return <Money amount={Math.abs(t.amount)} transfer className="font-medium" />
  return <Money amount={t.amount} signed transfer={text.neutral} muted={isIgnored(t)} className="font-semibold" />
}

const isIgnored = (t: Transaction) => !!t.ignored && t.ignored !== 'None'

/** The small mark on an ignored row, saying from what */
function IgnoredMark({ transaction: t, className = '' }: { transaction: Transaction; className?: string }) {
  const label = `Ignored ${IGNORE_LABELS[t.ignored ?? 'None'].toLowerCase()}`
  return (
    <span role="img" aria-label={label} data-tooltip={label} className={'flex shrink-0 text-text-muted ' + className}>
      <Icon name="ignored" size={16} />
    </span>
  )
}

/** Ticking rows: the box takes the icon's place on the row under the pointer, and on every row once one is ticked */
export type RowTick = { on: boolean; any: boolean; onChange: (on: boolean) => void }

type TableRowProps = RowProps & {
  tick?: RowTick
  date?: string
  editor?: RowEditor
  grip?: GripHandlers
  /** Opens the details panel; open marks the row whose details are showing */
  details?: { open: boolean; onOpen: (t: Transaction) => void }
  /** While the details panel is open the account column is left out */
  narrow?: boolean
}

/**
 * Desktop table row: drag handle, payee with its icon and note, category, account, amount, Details; date first (and no handle) when sorted by amount.
 * With an editor, each cell changes in place
 */
export function TransactionTableRow({ transaction: t, names, accountChosen, date, editor, grip, details, narrow, tick, dragKey, lifted, hidden }: TableRowProps) {
  const text = describe(t, names)
  const edit = text.editable ? editor : undefined
  const amount = <Amount transaction={t} text={text} accountChosen={accountChosen} />
  const payeeLook = text.payeeQuiet ? 'text-text-muted' : 'font-medium'
  return (
    <div
      data-row={hidden ? undefined : dragKey}
      data-lifted={lifted || undefined}
      className={`${hidden ? 'hidden' : 'grid'} group h-12 items-center gap-x-1 rounded-md pr-3 ${columns(!!date, !!narrow)} ${lifted ? 'border border-border-control bg-surface shadow-lifted' : details?.open ? 'bg-accent-tint' : 'hover:bg-surface-hover'}`}
    >
      {date ? (
        <span className="pl-3 text-label whitespace-nowrap text-text-muted">{date}</span>
      ) : lifted ? (
        <span className="flex justify-center text-text-muted">
          <Icon name="grip" size={16} />
        </span>
      ) : grip && text.editable ? (
        <button
          type="button"
          data-grip
          aria-label={`Move ${text.payee}`}
          data-tooltip="Drag to move, or press Space"
          {...grip}
          className="flex h-8 w-6 cursor-grab touch-none items-center justify-center rounded-sm text-text-faint opacity-0 group-hover:opacity-100 hover:text-text-muted focus-visible:opacity-100"
        >
          <Icon name="grip" size={16} />
        </button>
      ) : (
        <span />
      )}
      <span className={'flex min-w-0 items-center gap-2.5 ' + (date ? 'pl-3' : '')}>
        <span className="group/tick relative flex shrink-0">
          <span className={tick ? (tick.any ? 'invisible' : 'group-hover:invisible group-has-focus-visible/tick:invisible') + ' flex' : 'flex'}>
            <CategoryIcon icon={text.icon} kind={text.kind} size="row" />
          </span>
          {tick && (
            <label
              className={
                'absolute inset-0 flex cursor-pointer items-center justify-center ' +
                (tick.any ? '' : 'opacity-0 group-hover:opacity-100 has-focus-visible:opacity-100')
              }
            >
              <Checkbox checked={tick.on} onChange={tick.onChange} aria-label={`Select ${text.payee}`} />
            </label>
          )}
        </span>
        {edit && !text.transfer ? (
          <PayeeCell transaction={t} editor={edit} label={text.payee} className={payeeLook} />
        ) : (
          <CellText className={payeeLook}>{text.payee}</CellText>
        )}
        {t.notes && (
          <span
            role="img"
            aria-label={`Note: ${t.notes}`}
            data-tooltip={t.notes}
            tabIndex={0}
            className="flex size-7 shrink-0 items-center justify-center rounded-sm text-text-muted hover:bg-surface-hover hover:text-text"
          >
            <Icon name="note" size={16} />
          </span>
        )}
        <TagDots ids={tagsOf(t)} />
        {isIgnored(t) && <IgnoredMark transaction={t} />}
        {t.isPending && <span className="shrink-0 text-caption text-text-muted">Pending</span>}
        {edit && !text.locked && <DateCell transaction={t} editor={edit} label={text.payee} />}
      </span>
      {edit && text.split ? (
        <CellButton aria-label={`Category: Split, ${text.parts}`} data-tooltip={text.parts} onClick={() => edit.openDetails(t)}>
          {text.category}
        </CellButton>
      ) : edit && !text.transfer ? (
        <CategoryCell transaction={t} editor={edit} label={text.category} />
      ) : (
        <CellText className={text.transfer ? 'text-text-muted' : ''} data-tooltip={text.parts}>
          {text.category}
        </CellText>
      )}
      {narrow ? null : edit ? (
        text.transfer ? (
          <TransferCell transaction={t} editor={edit} label={text.account} />
        ) : (
          <AccountCell transaction={t} editor={edit} label={text.account} />
        )
      ) : (
        <CellText className="text-label text-text-secondary">{text.account}</CellText>
      )}
      {edit && text.split ? (
        // A split's amount is changed with its lines, in the panel
        <CellButton align="end" aria-label={`Amount: ${moneyText(t.amount, { signed: true })}, split`} onClick={() => edit.openDetails(t)}>
          {amount}
        </CellButton>
      ) : edit && !text.locked ? (
        <AmountCell transaction={t} editor={edit}>
          {amount}
        </AmountCell>
      ) : (
        <CellText align="end">{amount}</CellText>
      )}
      {details && text.editable && !lifted ? (
        <span className="flex justify-end">
          <Button
            variant="secondary"
            size="small"
            aria-label={`Details for ${text.payee}`}
            aria-expanded={details.open}
            data-tooltip={narrow ? 'Details' : undefined}
            onClick={() => details.onOpen(t)}
          >
            <Icon name="panel" size={16} />
            {!narrow && 'Details'}
          </Button>
        </span>
      ) : (
        <span />
      )}
    </div>
  )
}

/** The table's columns: a date first when sorted by amount, and no account column while the details panel is open */
const columns = (dated: boolean, narrow: boolean) =>
  dated
    ? narrow
      ? 'grid-cols-transactions-dated-narrow'
      : 'grid-cols-transactions-dated'
    : narrow
      ? 'grid-cols-transactions-narrow'
      : 'grid-cols-transactions'

/** Phone list row: icon, payee over category and account, then its tags, and the amount; the date leads the second line when sorted by amount. A row that can be changed opens with a tap and ends in › */
type ListRowProps = RowProps & { date?: string; onOpen?: (t: Transaction) => void; press?: PressHandlers }

export function TransactionListRow({ transaction: t, names, accountChosen, date, onOpen, press, dragKey, lifted, hidden }: ListRowProps) {
  const text = describe(t, names)
  const tags = useTagged(tagsOf(t))
  const opens = !!onOpen && text.editable
  const moves = !!press && text.editable
  const look =
    (hidden ? 'hidden' : 'flex') +
    ' min-h-17 w-full items-center gap-3 px-3.5 py-2.5 text-left ' +
    (lifted ? 'rounded-lg border border-border-control bg-surface shadow-lifted' : 'border-b border-divider last:border-0') +
    (moves ? ' select-none [-webkit-touch-callout:none]' : '')
  const rowProps = { 'data-row': hidden ? undefined : dragKey, 'data-lifted': lifted || undefined, ...(moves ? press : {}) }
  const content = (
    <>
      <CategoryIcon icon={text.icon} kind={text.kind} />
      <span className="flex min-w-0 flex-1 flex-col gap-0.5">
        <span className={'truncate ' + (text.payeeQuiet ? 'text-text-muted' : 'font-medium')}>{text.payee}</span>
        <span className="truncate text-caption text-text-muted">
          {date && `${date} · `}
          {t.isPending && 'Pending · '}
          {text.transfer ? text.account : `${text.category} · ${text.account}`}
        </span>
        {tags.length > 0 && (
          <span className="flex w-full flex-wrap gap-1 pt-1 text-text">
            {tags.map((x) => (
              <TagChip key={x.id} name={x.name} color={x.color} />
            ))}
          </span>
        )}
      </span>
      {isIgnored(t) && <IgnoredMark transaction={t} className="-mr-1.5" />}
      <Amount transaction={t} text={text} accountChosen={accountChosen} />
      {/* Rows that can't open keep the space, so amounts stay lined up */}
      {onOpen && (
        <span aria-hidden="true" className={'-ml-1 text-title text-chevron ' + (opens ? '' : 'invisible')}>
          ›
        </span>
      )}
    </>
  )
  if (!opens)
    return (
      <div {...rowProps} className={look}>
        {content}
      </div>
    )
  return (
    <button type="button" {...rowProps} onClick={() => onOpen?.(t)} className={look + ' cursor-pointer'}>
      {content}
    </button>
  )
}

type HeaderProps = {
  /** desc is High to Low, asc Low to High */
  amountSort: 'desc' | 'asc' | null
  onSortAmount: () => void
  narrow?: boolean
  /** Ticks everything the filters show, loaded or not */
  tickAll?: { on: boolean; onChange: (on: boolean) => void }
}

const SORT_TITLES = { desc: 'Amount: High to Low', asc: 'Amount: Low to High' } as const

/** The desktop table's column names; Amount sorts, and a Date column appears while it does */
export function TransactionTableHeader({ amountSort, onSortAmount, narrow = false, tickAll }: HeaderProps) {
  return (
    <div
      className={`sticky top-0 z-1 grid h-10 items-center gap-x-1 rounded-t-lg border-b border-border bg-surface pr-5 pl-2 text-caption font-semibold text-text-muted ${columns(!!amountSort, narrow)}`}
    >
      {amountSort ? <span className="pl-3">Date</span> : <span />}
      <span className={'relative ' + (amountSort ? 'pl-16' : 'pl-13')}>
        {tickAll && (
          <label className={'absolute inset-y-0 flex w-8 cursor-pointer items-center justify-center ' + (amountSort ? 'left-3' : 'left-0')}>
            <Checkbox checked={tickAll.on} onChange={tickAll.onChange} aria-label="Select all shown" />
          </label>
        )}
        Payee
      </span>
      <span className="pl-2.5">Category</span>
      {!narrow && <span className="pl-2.5">Account</span>}
      <span className="flex justify-end">
        <SortHeader label="Amount" direction={amountSort} title={amountSort ? SORT_TITLES[amountSort] : 'Sort by amount'} onClick={onSortAmount} />
      </span>
      <span />
    </div>
  )
}
