import { iconKind } from '../ledger/iconKind'
import { useEffect, useId, useState, type FormEvent } from 'react'
import { AmountInput } from '../../design/AmountInput'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { DatePicker } from '../../design/DatePicker'
import { entryDate } from '../../design/dates'
import { iconOf } from '../../design/icons'
import { Field } from '../../design/Input'
import { DROPDOWN_BUTTON } from '../../design/Menu'
import { Money } from '../../design/Money'
import { Picker, type PickerOption } from '../../design/Picker'
import { FromYourBank } from '../inbox/FromYourBank'
import { useToday } from '../ledger/useLedger'
import { TransferFields } from '../quick-add/TransferFields'
import { useAccountChoices } from '../quick-add/useQuickAddData'
import { describe, ruleFrom, type RowNames } from './rowText'
import { linesOf, requestLines, sameLines, splitProblem, startSplit, toCents, type SplitLine } from './split'
import type { IgnoreLevel, RuleBody } from '../rules/useRules'
import { SplitEditor } from './SplitEditor'
import { TransactionActions } from './TransactionActions'
import { TransactionHistory } from './TransactionHistory'
import { transferBody, type EntryChange, type TransactionEdits, type TransferChange } from './useTransactionEdits'
import type { Transaction } from './useTransactions'
import { CloseButton } from '../../design/CloseButton'

type DetailsPanelProps = {
  transaction: Transaction
  names: RowNames
  edits: TransactionEdits
  onClose: () => void
  /** Opens with the category already split in two */
  startSplit?: boolean
  /** Opens the rule form, which the page holds so it stays when the row leaves the list */
  onAddRule: (initial: Partial<RuleBody>) => void
}

/**
 * Desktop: a transaction's date, account, notes and history beside the list. Changes wait for Save, like the phone's edit screen;
 * a field left alone follows the row, so a change made in the row meanwhile is never undone
 */
export function DetailsPanel({ transaction: t, names, edits, onClose, onAddRule, startSplit: splitting = false }: DetailsPanelProps) {
  const formId = useId()
  const titleId = useId()
  const today = useToday()
  const choices = useAccountChoices(today)
  const text = describe(t, names)
  const sides = text.transfer ? transferBody(t) : null

  const [date, setDate] = useState<string | null>(null)
  const [accountId, setAccountId] = useState<string | null>(null)
  const [fromId, setFromId] = useState<string | null>(null)
  const [toId, setToId] = useState<string | null>(null)
  const [reviewed, setReviewed] = useState<boolean | null>(null)
  const [ignore, setIgnore] = useState<IgnoreLevel | null>(null)
  const [note, setNote] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  // Untouched, the lines and amount follow the row like the other fields
  const [draft, setDraft] = useState<SplitLine[] | null>(() =>
    splitting && t.lines.length === 1 ? startSplit(t.lines[0].categoryId, Math.abs(t.amount).toFixed(2), t.lines[0].tagIds) : null,
  )
  const [typed, setTyped] = useState<string | null>(null)
  // Tags of an unsplit charge; once there is a draft they live in its lines
  const [tags, setTags] = useState<string[] | null>(null)

  const saved = linesOf(t)
  const lines = draft ?? (tags && saved.length === 1 ? [{ ...saved[0], tagIds: tags }] : saved)
  const amount = typed ?? Math.abs(t.amount).toFixed(2)
  const total = toCents(amount)
  const direction = t.amount < 0 ? -1 : 1
  const split = lines.length > 1
  const category = names.categories.get(lines[0]?.categoryId ?? '')

  const shown = {
    date: date ?? t.date,
    accountId: accountId ?? t.accountId,
    fromId: fromId ?? sides?.fromAccountId ?? '',
    toId: toId ?? sides?.toAccountId ?? '',
    notes: (note ?? t.notes ?? '').trim() || null,
  }
  const entry: EntryChange = {}
  const move: TransferChange = {}
  if (shown.date !== t.date) entry.date = move.date = shown.date
  if (shown.notes !== t.notes) entry.notes = move.notes = shown.notes
  const ignored = ignore ?? t.ignored ?? 'None'
  if (!sides && ignored !== (t.ignored ?? 'None')) entry.ignored = ignored
  if (sides) {
    if (shown.fromId !== sides.fromAccountId) move.fromAccountId = shown.fromId
    if (shown.toId !== sides.toAccountId) move.toAccountId = shown.toId
  } else if (shown.accountId !== t.accountId) entry.accountId = shown.accountId
  if (!sides && (draft || typed !== null || tags)) {
    const next = requestLines(lines, total, direction)
    const signed = (direction * total) / 100
    if (signed !== t.amount || !sameLines(t, next)) {
      entry.lines = next
      entry.amount = signed
    }
  }
  const edited = Object.keys(sides ? move : entry).length > 0
  const marked = reviewed !== null && reviewed !== (t.review === 'Reviewed')
  const changed = edited || marked
  const valid = sides
    ? shown.fromId !== '' && shown.toId !== '' && shown.fromId !== shown.toId
    : !entry.lines || (total > 0 && (!split || splitProblem(lines, total) === null))

  // Esc closes like Cancel, unless a list or calendar inside is open
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== 'Escape' || document.querySelector('dialog[open], :popover-open')) return
      edits.dismiss()
      onClose()
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [edits, onClose])

  const cancel = () => {
    edits.dismiss()
    onClose()
  }

  const commit = async () => {
    setBusy(true)
    const saved =
      !edited || (await (sides ? edits.changeTransfer(t, move, `Saved ${text.payee}`) : edits.changeEntry(t, entry, `Saved ${text.payee}`)))
    const noted = !saved || !marked || (await edits.review([t.id], reviewed ? 'Reviewed' : 'Unreviewed', edited ? undefined : `Saved ${text.payee}`))
    setBusy(false)
    return saved && noted
  }

  const save = async (e: FormEvent) => {
    e.preventDefault()
    if (changed && valid && !busy && (await commit())) onClose()
  }

  // Changes are saved first, so the rule never meets an unsaved edit
  const addRule = async () => {
    if (changed && !(await commit())) return
    onAddRule({ ...ruleFrom(t, names), amount: total / 100, accountId: shown.accountId, categoryId: split ? null : (lines[0]?.categoryId ?? null), tagIds: split ? [] : lines[0].tagIds })
    if (changed) return onClose()
    // A field set back to what it was must follow the row again, or the next Save would undo the rule
    setIgnore(null)
    setDraft(null)
    setTags(null)
  }

  const remove = async () => {
    setBusy(true)
    const removed = await edits.remove(t, text.payee)
    setBusy(false)
    if (removed) onClose()
  }

  const options = choices.accounts.map(choices.choice)
  const entryOptions = choices.accounts.filter((a) => a.trackedBy === 'Transactions' || a.id === t.accountId).map(choices.choice)
  const pick = (id: string) => options.find((o) => o.value === id)

  return (
    <aside
      aria-labelledby={titleId}
      className="sticky top-7 flex max-h-details-max w-details shrink-0 flex-col self-start overflow-hidden rounded-lg border border-border bg-surface"
    >
      <header className="flex items-start justify-between gap-2 px-5 pt-5 pb-3">
        <h2 id={titleId} className="min-w-0 truncate pt-1.5 text-heading font-semibold">
          {text.payee}
        </h2>
        <CloseButton onClick={cancel} />
      </header>
      <form id={formId} onSubmit={save} className="flex min-h-0 flex-auto flex-col gap-3.5 overflow-y-auto px-5 pb-5">
        {!text.locked && (split || text.split) ? (
          <Field label="Amount">
            <AmountInput
              size="field"
              aria-label="Amount"
              value={amount}
              onChange={(value) => value !== amount && setTyped(value)}
              sign={direction < 0 ? '−' : '+'}
            />
          </Field>
        ) : (
          <span className="text-figure font-bold tracking-tight">
            {text.transfer ? <Money amount={Math.abs(t.amount)} transfer /> : <Money amount={t.amount} signed transfer={text.neutral} />}
          </span>
        )}
        {!sides && (
          <div className="flex flex-col gap-1.5 text-label text-text-muted">
            <span className="font-medium">Category</span>
            <span className="flex items-center gap-2 text-body text-text">
              {!split && category && <CategoryIcon icon={iconOf(category)} kind={iconKind(category)} size="menu" />}
              <span className="min-w-0 flex-1 truncate">{split ? 'Split' : (category?.name ?? 'Uncategorized')}</span>
            </span>
          </div>
        )}
        {text.locked ? (
          <div className="flex flex-col gap-1.5 text-label text-text-muted">
            <span className="font-medium">Date</span>
            <span className="text-body text-text">{entryDate(t.date, today)}</span>
          </div>
        ) : (
          <Field label="Date">
            <DatePicker title="Date" value={shown.date} today={today} onChange={setDate}>
              {(trigger) => (
                <button type="button" {...trigger} className={DROPDOWN_BUTTON}>
                  <span className="min-w-0 flex-1 truncate">{entryDate(shown.date, today)}</span>
                  <span aria-hidden="true" className="text-caption text-text-faint">
                    ▾
                  </span>
                </button>
              )}
            </DatePicker>
          </Field>
        )}
        {sides ? (
          <TransferFields
            options={options}
            from={pick(shown.fromId)}
            to={pick(shown.toId)}
            onFrom={setFromId}
            onTo={setToId}
            onSwap={() => {
              setFromId(shown.toId)
              setToId(shown.fromId)
            }}
          />
        ) : (
          <AccountField label="Account" title="Account" options={entryOptions} value={pick(shown.accountId)} onChange={setAccountId} />
        )}
        <TransactionActions
          note={note ?? t.notes ?? ''}
          onNote={setNote}
          charge={
            sides
              ? undefined
              : {
                  onCreateRule: busy || (changed && !valid) ? undefined : () => void addRule(),
                  tags: split ? undefined : { value: lines[0].tagIds, onChange: (tagIds) => (draft ? setDraft([{ ...draft[0], tagIds }]) : setTags(tagIds)) },
                  onSplit: () => setDraft(startSplit(lines[0].categoryId, amount, lines[0].tagIds)),
                  splitEditor: split && <SplitEditor transaction={t} lines={lines} total={total} direction={direction} onChange={setDraft} />,
                  splitStarted: split && t.lines.length === 1,
                  ignored,
                  onIgnore: setIgnore,
                }
          }
          status={t.review}
          reviewed={reviewed ?? t.review === 'Reviewed'}
          onReviewed={setReviewed}
        />
        {edits.problem && (
          <p role="alert" className="text-caption text-warning">
            Not saved: {edits.problem.message}
          </p>
        )}
        <FromYourBank transactionId={t.id} framed="panel" />
        <div className="border-t border-divider pt-3.5">
          <TransactionHistory transaction={t} />
        </div>
        <div className="border-t border-divider pt-3.5">
          <Button variant="danger" disabled={busy} onClick={remove}>
            Delete transaction
          </Button>
        </div>
      </form>
      <footer className="flex justify-end gap-2 border-t border-border px-5 py-3">
        <Button variant="secondary" onClick={cancel}>
          Cancel
        </Button>
        <Button type="submit" form={formId} disabled={!changed || !valid || busy}>
          Save
        </Button>
      </footer>
    </aside>
  )
}

type AccountFieldProps = {
  label: string
  title: string
  options: PickerOption<string>[]
  value: PickerOption<string> | undefined
  onChange: (id: string) => void
}

/** A labelled account dropdown, its balance under it */
function AccountField({ label, title, options, value, onChange }: AccountFieldProps) {
  return (
    <div className="flex flex-col gap-1.5 text-label text-text-muted">
      <span className="font-medium">{label}</span>
      <Picker title={title} options={options} value={value?.value ?? null} onChange={onChange}>
        {(trigger) => (
          <button type="button" aria-label={`${label}: ${value?.label ?? 'choose an account'}`} {...trigger} className={DROPDOWN_BUTTON}>
            {value?.icon && <CategoryIcon icon={value.icon} size="menu" />}
            <span className="min-w-0 flex-1 truncate">{value?.label ?? 'Choose'}</span>
            <span aria-hidden="true" className="text-caption text-text-faint">
              ▾
            </span>
          </button>
        )}
      </Picker>
      {value?.detail && <span className="text-caption">{value.detail}</span>}
    </div>
  )
}
