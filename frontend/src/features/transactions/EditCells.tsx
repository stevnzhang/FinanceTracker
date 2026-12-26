import { useId, useRef, useState, type KeyboardEvent, type ReactNode } from 'react'
import { signedAmountValue } from '../../design/amount'
import { DatePicker } from '../../design/DatePicker'
import { entryDate } from '../../design/dates'
import { CELL_INPUT, CellButton, CellInput } from '../../design/EditableCell'
import { GroupedList, type OptionGroup } from '../../design/GroupedList'
import { Icon } from '../../design/Icon'
import { MenuOption } from '../../design/Menu'
import { moneyText } from '../../design/moneyText'
import { Picker, type PickerOption } from '../../design/Picker'
import { Popover } from '../../design/Popover'
import { matchPayees, payeeNamed, type Payee } from '../quick-add/useQuickAddData'
import { transferBody, type TransactionEdits } from './useTransactionEdits'
import type { Transaction } from './useTransactions'

/** What the desktop cells offer and how they save */
export type RowEditor = {
  edits: TransactionEdits
  payees: Payee[]
  /** Spending then income, each category with its icon */
  categories: OptionGroup<string>[]
  /** Accounts an entry can be in: open and tracked by their transactions */
  entryAccounts: PickerOption<string>[]
  /** Accounts a transfer can use: every open one */
  transferAccounts: PickerOption<string>[]
  accountName: (id: string) => string
  today: string
  /** Opens the details panel, with a split started if asked */
  openDetails: (t: Transaction, startSplit?: boolean) => void
}

type CellProps = { transaction: Transaction; editor: RowEditor }

/** Payee: a text box that suggests your payees; a name you haven't used before becomes a new payee */
export function PayeeCell({ transaction: t, editor, label, className }: CellProps & { label: string; className: string }) {
  const [editing, setEditing] = useState(false)
  if (!editing)
    return (
      <CellButton aria-label={`Payee: ${label}`} onClick={() => setEditing(true)} className={className}>
        {label}
      </CellButton>
    )
  return (
    <PayeeInput
      initial={t.payeeId ? label : ''}
      payees={editor.payees}
      onDone={(payee) => {
        setEditing(false)
        if (!payee || (payee.id !== null && payee.id === t.payeeId)) return
        // An existing payee brings its usual category, which can still be changed after
        const usualId = editor.payees.find((p) => p.id === payee.id)?.defaultCategoryId
        const usual = editor.categories.flatMap((g) => g.options).find((o) => o.value === usualId)
        const fill = usual && t.lines.length === 1 && usual.value !== t.lines[0].categoryId
        if (fill) void editor.edits.changeEntry(t, { payee, categoryId: usual.value }, `Changed payee to ${payee.name} and category to ${usual.label}`)
        else void editor.edits.changeEntry(t, { payee }, `Changed payee to ${payee.name}`)
      }}
    />
  )
}

type PayeeInputProps = { initial: string; payees: Payee[]; onDone: (payee: { id: string | null; name: string } | null) => void }

// Enter picks the highlighted suggestion or saves the typed name; Esc closes the suggestions, then the box
export function PayeeInput({ initial, payees, onDone }: PayeeInputProps) {
  const listId = useId()
  const [text, setText] = useState(initial)
  const [active, setActive] = useState(-1)
  const [dismissed, setDismissed] = useState(false)
  const done = useRef(false)
  const typed = text.trim()
  const matches = typed && typed.toLowerCase() !== initial.toLowerCase() ? matchPayees(payees, typed) : []
  const open = !dismissed && matches.length > 0

  const finish = (payee: { id: string | null; name: string } | null) => {
    if (done.current) return
    done.current = true
    onDone(payee)
  }
  const save = () => {
    if (!typed) return finish(null)
    const known = payeeNamed(payees, typed)
    finish(known ? { id: known.id, name: known.name } : { id: null, name: typed })
  }
  const keys = (e: KeyboardEvent) => {
    if (open && (e.key === 'ArrowDown' || e.key === 'ArrowUp')) {
      const step = e.key === 'ArrowDown' ? 1 : -1
      setActive((i) => (i + step + matches.length) % matches.length)
    } else if (e.key === 'Enter') {
      const match = open ? matches[active] : undefined
      if (match) finish({ id: match.id, name: match.name })
      else save()
    } else if (e.key === 'Escape') {
      if (open) setDismissed(true)
      else finish(null)
    } else return
    e.preventDefault()
    e.stopPropagation()
  }

  return (
    <span className="relative flex min-w-0 flex-1">
      <input
        // The cell opens on a click, so the box takes the focus at once
        autoFocus
        role="combobox"
        aria-label="Payee"
        aria-expanded={open}
        aria-autocomplete="list"
        aria-activedescendant={open && matches[active] ? `${listId}-${active}` : undefined}
        autoComplete="off"
        value={text}
        onChange={(e) => {
          setText(e.target.value)
          setDismissed(false)
          setActive(e.target.value.trim() ? 0 : -1)
        }}
        onFocus={(e) => e.currentTarget.select()}
        onBlur={save}
        onKeyDown={keys}
        className={`${CELL_INPUT} font-medium`}
      />
      {open && (
        <Popover role="listbox" label="Payees" align="start" width="w-65" onClose={() => setDismissed(true)} takeFocus={false}>
          {matches.map((p, i) => (
            <MenuOption key={p.id} id={`${listId}-${i}`} label={p.name} active={i === active} onSelect={() => finish({ id: p.id, name: p.name })} />
          ))}
          <span className="mt-1 border-t border-divider px-2.5 pt-2 pb-1 text-caption text-text-muted">↑↓ to choose · Enter to pick</span>
        </Popover>
      )}
    </span>
  )
}

const SPLIT = 'split'

/** Category: a list of your categories, spending then income, then Split… */
export function CategoryCell({ transaction: t, editor, label }: CellProps & { label: string }) {
  const [open, setOpen] = useState(false)
  const current = t.lines[0]?.categoryId ?? null
  const name = (id: string) => editor.categories.flatMap((g) => g.options).find((o) => o.value === id)?.label ?? ''

  return (
    <span className="relative flex min-w-0">
      <CellButton open={open} aria-haspopup="listbox" aria-expanded={open} aria-label={`Category: ${label}`} onClick={() => setOpen(!open)}>
        {label}
      </CellButton>
      {open && (
        <GroupedList
          label="Category"
          groups={[...editor.categories, { options: [{ value: SPLIT, label: 'Split…' }] }]}
          value={current}
          onClose={() => setOpen(false)}
          onPick={(id) => {
            setOpen(false)
            if (id === SPLIT) editor.openDetails(t, true)
            else if (id && id !== current) void editor.edits.changeEntry(t, { categoryId: id }, `Changed category to ${name(id)}`)
          }}
        />
      )}
    </span>
  )
}

/** Account: which account the entry is in */
export function AccountCell({ transaction: t, editor, label }: CellProps & { label: string }) {
  return (
    <Picker
      title="Account"
      options={editor.entryAccounts}
      value={t.accountId}
      onChange={(id) => {
        if (id !== t.accountId) void editor.edits.changeEntry(t, { accountId: id }, `Moved to ${editor.accountName(id)}`)
      }}
    >
      {(trigger) => (
        <CellButton {...trigger} open={trigger['aria-expanded']} aria-label={`Account: ${label}`} className="text-label text-text-secondary">
          {label}
        </CellButton>
      )}
    </Picker>
  )
}

/** Date: a calendar button shown on row hover or focus; a new day saves at once, the row goes to the end of that day, and Undo puts it back in its place */
export function DateCell({ transaction: t, editor, label }: CellProps & { label: string }) {
  const pick = (date: string) => {
    if (date === t.date) return
    const message = `Moved ${label} to ${entryDate(date, editor.today)}`
    void editor.edits.move(t, { beforeId: null, afterId: null, date }, message)
  }
  return (
    <DatePicker title="Date" value={t.date} today={editor.today} onChange={pick}>
      {(trigger) => (
        <button
          type="button"
          {...trigger}
          aria-label={`Date: ${entryDate(t.date, editor.today)}`}
          data-tooltip="Change date"
          className={
            'flex size-7 shrink-0 cursor-pointer items-center justify-center rounded-sm text-text-muted hover:bg-surface-subtle hover:text-text focus-visible:opacity-100 ' +
            (trigger['aria-expanded'] ? 'bg-surface-subtle text-text opacity-100' : 'opacity-0 group-hover:opacity-100')
          }
        >
          <Icon name="calendar" size={16} />
        </button>
      )}
    </DatePicker>
  )
}

/** A transfer's accounts: From and To lists with a swap between them; each pick saves and the panel stays open */
export function TransferCell({ transaction: t, editor, label }: CellProps & { label: string }) {
  const [open, setOpen] = useState(false)
  const { fromAccountId: from, toAccountId: to } = transferBody(t)
  const set = (f: string, tt: string) => {
    if (f === from && tt === to) return
    void editor.edits.changeTransfer(t, { fromAccountId: f, toAccountId: tt }, `Changed transfer to ${editor.accountName(f)} → ${editor.accountName(tt)}`)
  }

  return (
    <span className="relative flex min-w-0">
      <CellButton
        open={open}
        aria-haspopup="dialog"
        aria-expanded={open}
        aria-label={`Accounts: ${label}`}
        onClick={() => setOpen(!open)}
        className="text-label text-text-secondary"
      >
        {label}
      </CellButton>
      {open && <TransferPanel options={editor.transferAccounts} from={from} to={to} onSet={set} onClose={() => setOpen(false)} />}
    </span>
  )
}

type TransferPanelProps = {
  options: PickerOption<string>[]
  from: string
  to: string
  onSet: (from: string, to: string) => void
  onClose: () => void
}

// Arrow keys move through both lists, skipping the account the other side already has; Enter picks, Esc closes
function TransferPanel({ options, from, to, onSet, onClose }: TransferPanelProps) {
  const listId = useId()
  const rows = [...options.map((o) => ({ side: 'from' as const, o })), ...options.map((o) => ({ side: 'to' as const, o }))]
  const usable = (i: number) => (rows[i].side === 'from' ? rows[i].o.value !== to : rows[i].o.value !== from)
  const [active, setActive] = useState(() => Math.max(0, rows.findIndex((r) => r.side === 'from' && r.o.value === from)))
  const pick = (i: number) => {
    const r = rows[i]
    if (!usable(i)) return
    if (r.side === 'from') onSet(r.o.value, to)
    else onSet(from, r.o.value)
  }
  const keys = (e: KeyboardEvent) => {
    const moves: Record<string, number> = { ArrowDown: 1, ArrowUp: -1 }
    if (e.key in moves) {
      let i = active
      do i = (i + moves[e.key] + rows.length) % rows.length
      while (!usable(i) && i !== active)
      setActive(i)
    } else if (e.key === 'Enter') pick(active)
    else if (e.key === 'Escape') onClose()
    else return
    e.preventDefault()
    e.stopPropagation()
  }
  const side = (name: 'from' | 'to', title: string): ReactNode => (
    <div role="listbox" aria-label={title} className="flex flex-col">
      {rows.map((r, i) =>
        r.side !== name ? null : (
          <MenuOption
            key={r.o.value}
            id={`${listId}-${i}`}
            label={r.o.label}
            icon={r.o.icon}
            selected={r.o.value === (name === 'from' ? from : to)}
            disabled={!usable(i)}
            active={i === active}
            onSelect={() => pick(i)}
          />
        ),
      )}
    </div>
  )

  return (
    <Popover role="dialog" label="Transfer accounts" align="start" width="w-65 overflow-y-auto" onClose={onClose} onKeyDown={keys} activeDescendant={`${listId}-${active}`}>
      <span className="shrink-0 px-2.5 py-1 text-micro font-semibold text-text-muted">From</span>
      {side('from', 'From account')}
      <div className="flex shrink-0 items-center gap-2 py-1">
        <span aria-hidden="true" className="flex-1 border-t border-divider" />
        <button
          type="button"
          aria-label="Swap From and To"
          data-tooltip="Swap From and To"
          onClick={() => onSet(to, from)}
          className="flex size-8 cursor-pointer items-center justify-center rounded-full border border-border-control bg-surface text-text-secondary hover:bg-surface-hover"
        >
          <Icon name="swap" size={16} />
        </button>
        <span aria-hidden="true" className="flex-1 border-t border-divider" />
      </div>
      <span className="shrink-0 px-2.5 py-1 text-micro font-semibold text-text-muted">To</span>
      {side('to', 'To account')}
    </Popover>
  )
}

/** Amount: typed with an optional + or −, which sets money in or out; without one it stays as it was. A transfer has no sign */
export function AmountCell({ transaction: t, editor, children }: CellProps & { children: ReactNode }) {
  const [editing, setEditing] = useState(false)
  const transfer = t.transferGroupId !== null
  const size = Math.abs(t.amount).toFixed(2)

  if (!editing)
    return (
      <CellButton align="end" aria-label={`Amount: ${transfer ? moneyText(Math.abs(t.amount)) : moneyText(t.amount, { signed: true })}`} onClick={() => setEditing(true)}>
        {children}
      </CellButton>
    )
  return (
    <CellInput
      align="end"
      inputMode="decimal"
      aria-label="Amount"
      initial={transfer || t.amount > 0 ? size : `-${size}`}
      className="font-semibold tabular-nums"
      onCancel={() => setEditing(false)}
      onCommit={(text) => {
        setEditing(false)
        const value = signedAmountValue(text, t.amount < 0 ? -1 : 1)
        if (value === null) return
        if (transfer) {
          const amount = Math.abs(value)
          if (amount !== Math.abs(t.amount)) void editor.edits.changeTransfer(t, { amount }, `Changed amount to ${moneyText(amount)}`)
        } else if (value !== t.amount) void editor.edits.changeEntry(t, { amount: value }, `Changed amount to ${moneyText(value, { signed: true })}`)
      }}
    />
  )
}
