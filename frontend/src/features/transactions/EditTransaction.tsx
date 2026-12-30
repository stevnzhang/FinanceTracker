import { iconKind } from '../ledger/iconKind'
import { useId, useState, type FormEvent } from 'react'
import { AmountInput } from '../../design/AmountInput'
import { amountValue } from '../../design/amount'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { DatePicker } from '../../design/DatePicker'
import { entryDate } from '../../design/dates'
import { FullScreen } from '../../design/FullScreen'
import { Icon } from '../../design/Icon'
import { iconOf } from '../../design/icons'
import { DROPDOWN_BUTTON_QUIET } from '../../design/Menu'
import { Money } from '../../design/Money'
import { moneyText } from '../../design/moneyText'
import { FORM_ROW, FORM_ROW_LABEL, FORM_ROWS } from '../../design/patterns'
import { Picker } from '../../design/Picker'
import { SegmentedControl } from '../../design/SegmentedControl'
import { Skeleton } from '../../design/Skeleton'
import { FromYourBank } from '../inbox/FromYourBank'
import { useCategories, usePayees, useToday } from '../ledger/useLedger'
import { CategoryGrid } from '../quick-add/CategoryGrid'
import { PayeeField } from '../quick-add/PayeeField'
import { TransferFields } from '../quick-add/TransferFields'
import { payeeNamed, useAccountChoices } from '../quick-add/useQuickAddData'
import { rowLabel, ruleFrom } from './rowText'
import { linesOf, requestLines, sameLines, splitProblem, startSplit, toCents, type SplitLine } from './split'
import type { RuleBody } from '../rules/useRules'
import { sameTags } from '../tags/useTags'
import { SplitEditor } from './SplitEditor'
import { TransactionActions } from './TransactionActions'
import { TransactionHistory } from './TransactionHistory'
import type { RowNames } from './TransactionRow'
import { transferBody, type EntryChange, type TransactionEdits, type TransferChange } from './useTransactionEdits'
import type { Transaction } from './useTransactions'

type EditTransactionProps = {
  transaction: Transaction
  names: RowNames
  edits: TransactionEdits
  onClose: () => void
  /** Opens the rule form, which the page holds so it stays when the row leaves the list */
  onAddRule: (initial: Partial<RuleBody>) => void
}

/** The whole screen to change a transaction, or a panel when opened from a figure on desktop; nothing is focused until you tap what to change, and Save sends only what changed */
export function EditTransaction({ transaction: t, names, edits, onClose, onAddRule }: EditTransactionProps) {
  const formId = useId()
  const today = useToday()
  const choices = useAccountChoices(today)
  const categories = useCategories()
  const payees = usePayees()

  const transfer = t.transferGroupId !== null
  // A connected bank sets its charge's amount and date
  const locked = t.bankName != null
  const wasSplit = t.lines.length > 1
  const sides = transfer ? transferBody(t) : null
  const current = wasSplit ? null : (t.lines[0]?.categoryId ?? null)

  const [sign, setSign] = useState<'out' | 'in'>(t.amount < 0 ? 'out' : 'in')
  const [amount, setAmount] = useState(Math.abs(t.amount).toFixed(2))
  const [payee, setPayee] = useState({ name: (t.payeeId && names.payees.get(t.payeeId)?.name) || '', id: t.payeeId })
  const [categoryId, setCategoryId] = useState(current)
  const [lines, setLines] = useState<SplitLine[] | null>(() => (wasSplit ? linesOf(t) : null))
  const [accountId, setAccountId] = useState(t.accountId)
  // Tags of an unsplit charge; a split's are on its lines
  const [tags, setTags] = useState<string[]>(t.lines[0]?.tagIds ?? [])
  const [fromId, setFromId] = useState(sides?.fromAccountId ?? '')
  const [toId, setToId] = useState(sides?.toAccountId ?? '')
  const [date, setDate] = useState(t.date)
  const [note, setNote] = useState(t.notes ?? '')
  const [reviewed, setReviewed] = useState(t.review === 'Reviewed')
  const [busy, setBusy] = useState(false)
  const [ignored, setIgnored] = useState(t.ignored ?? 'None')
  const [picking, setPicking] = useState(false)

  const all = categories.data ?? []
  // Archived categories are left out, unless the transaction already has one
  const usable = all.filter((c) => (!c.archived && !c.mergedIntoId && c.role === null) || c.id === current)
  const spending = usable.filter((c) => c.kind === 'Expense')
  const income = usable.filter((c) => c.kind === 'Income')
  const groups = [
    { label: 'Spending', categories: spending },
    { label: 'Income', income: true, categories: income },
    { label: 'Not spending', categories: usable.filter((c) => c.kind === 'Transfer') },
  ]
  const category = all.find((c) => c.id === categoryId)
  const entryAccounts = choices.accounts.filter((a) => a.trackedBy === 'Transactions' || a.id === t.accountId)
  const account = choices.accounts.find((a) => a.id === accountId)
  const choice = (id: string) => {
    const a = choices.accounts.find((x) => x.id === id)
    return a ? choices.choice(a) : undefined
  }

  const value = amountValue(amount)
  const signed = value === null ? null : sign === 'out' ? -value : value
  const total = toCents(amount)
  const direction = sign === 'out' ? -1 : 1
  const categorized = lines ? splitProblem(lines, total) === null : categoryId !== null || locked
  const ready = transfer ? fromId !== '' && toId !== '' && fromId !== toId : payee.name.trim() !== '' && categorized
  const canSave = value !== null && ready && !busy

  const cancel = () => {
    edits.dismiss()
    onClose()
  }

  // What Save would send; null when nothing was changed
  const pending = () => {
    if (value === null || signed === null) return null
    const notes = note.trim() || null
    let saving: (() => Promise<boolean>) | null = null
    if (transfer && sides) {
      const change: TransferChange = {}
      if (fromId !== sides.fromAccountId) change.fromAccountId = fromId
      if (toId !== sides.toAccountId) change.toAccountId = toId
      if (value !== sides.amount) change.amount = value
      if (date !== t.date) change.date = date
      if (notes !== t.notes) change.notes = notes
      if (Object.keys(change).length) saving = () => edits.changeTransfer(t, change, `Saved transfer of ${moneyText(value)}`)
    } else {
      const change: EntryChange = {}
      const name = payee.name.trim()
      const payeeId = payee.id ?? payeeNamed(payees.data ?? [], name)?.id ?? null
      if (payeeId !== t.payeeId || (payeeId === null && name !== '')) change.payee = { id: payeeId, name }
      if (lines || wasSplit || !sameTags(tags, t.lines[0]?.tagIds)) {
        const next = lines ? requestLines(lines, total, direction) : [{ categoryId, amount: signed, tagIds: tags }]
        if (signed !== t.amount || !sameLines(t, next)) {
          change.amount = signed
          change.lines = next
        }
      } else {
        if (signed !== t.amount) change.amount = signed
        if (categoryId !== null && categoryId !== current) change.categoryId = categoryId
      }
      if (accountId !== t.accountId) change.accountId = accountId
      if (date !== t.date) change.date = date
      if (notes !== t.notes) change.notes = notes
      if (ignored !== (t.ignored ?? 'None')) change.ignored = ignored
      if (Object.keys(change).length) saving = () => edits.changeEntry(t, change, `Saved ${name} ${moneyText(signed, { signed: true })}`)
    }
    const marked = reviewed !== (t.review === 'Reviewed')
    return saving || marked ? { saving, marked } : null
  }
  const changes = pending()
  const dirty = value === null || changes !== null

  const commit = async () => {
    if (!changes) return true
    const { saving, marked } = changes
    setBusy(true)
    const saved = !saving || (await saving())
    const noted = !saved || !marked || (await edits.review([t.id], reviewed ? 'Reviewed' : 'Unreviewed', saving ? undefined : `Saved ${rowLabel(t, names)}`))
    setBusy(false)
    return saved && noted
  }

  const save = async (e: FormEvent) => {
    e.preventDefault()
    if (canSave && (await commit())) onClose()
  }

  // Changes are saved first, so the rule never meets an unsaved edit
  const addRule = async () => {
    if (dirty && !(await commit())) return
    const from = ruleFrom(t, names)
    onAddRule({ keyword: payee.name.trim() || from.keyword, amount: value, accountId, categoryId: lines ? null : categoryId, tagIds: lines ? [] : tags })
    if (dirty) onClose()
  }

  const remove = async () => {
    setBusy(true)
    const removed = await edits.remove(t, rowLabel(t, names))
    setBusy(false)
    if (removed) onClose()
  }

  const dropdownEnd = (
    <span aria-hidden="true" className="text-caption text-text-faint">
      ▾
    </span>
  )
  const body = !choices.ready || !categories.data ? (
    <div className="flex flex-col gap-4">
      <Skeleton className="h-12 w-full rounded-lg" />
      <Skeleton className="mx-auto h-16 w-56 rounded-lg" />
      <Skeleton className="h-64 w-full rounded-lg" />
    </div>
  ) : (
    <form id={formId} onSubmit={save} className="flex flex-col gap-4">
      {!transfer && !locked && (
        <SegmentedControl
          label="Money direction"
          options={[
            { value: 'out', label: 'Spent' },
            { value: 'in', label: 'Received' },
          ]}
          value={sign}
          onChange={setSign}
        />
      )}
      <div className="flex flex-col items-center gap-1">
        {locked ? (
          <Money amount={transfer ? Math.abs(t.amount) : t.amount} signed={!transfer} transfer={transfer} className="flex h-16 items-center text-figure font-bold" />
        ) : (
          <AmountInput
            size="big"
            aria-label="Amount"
            value={amount}
            onChange={setAmount}
            sign={transfer ? '' : sign === 'out' ? '−' : '+'}
            className={transfer ? 'text-transfer-ink' : sign === 'in' ? 'text-accent' : ''}
          />
        )}
      </div>

      {transfer && (
        <TransferFields
          options={choices.accounts.map(choices.choice)}
          from={choice(fromId)}
          to={choice(toId)}
          onFrom={setFromId}
          onTo={setToId}
          onSwap={() => {
            setFromId(toId)
            setToId(fromId)
          }}
        />
      )}

      <div className={FORM_ROWS}>
        {!transfer && (
          <>
            <PayeeField
              row
              value={payee}
              onType={(name) => setPayee({ name, id: null })}
              onPick={(p) => {
                setPayee({ name: p.name, id: p.id })
                // An existing payee brings its usual category, which can still be changed
                const usual = usable.find((c) => c.id === p.defaultCategoryId && !c.archived)
                if (usual && !wasSplit && !lines) setCategoryId(usual.id)
              }}
              payees={payees.data ?? []}
              frequent={[]}
              categoryName={(id) => all.find((c) => c.id === id)?.name}
              desktop={false}
            />
            {lines ? (
              <div className={FORM_ROW}>
                <span className={FORM_ROW_LABEL}>Category</span>
                <span className="px-4 text-field">Split</span>
              </div>
            ) : (
              <div className={FORM_ROW}>
                <button
                  type="button"
                  aria-expanded={picking}
                  onClick={() => setPicking(!picking)}
                  className="flex min-w-0 flex-1 cursor-pointer items-center gap-2 self-stretch text-left"
                >
                  <span className={FORM_ROW_LABEL}>Category</span>
                  <span className="flex min-w-0 flex-1 items-center gap-2 border border-transparent px-4 text-field">
                    {category && <CategoryIcon icon={iconOf(category)} kind={iconKind(category)} size="menu" />}
                    <span className={'min-w-0 flex-1 truncate ' + (category ? '' : 'text-text-muted')}>{category?.name ?? 'Pick a category'}</span>
                    <Icon name="chevronDown" size={18} className={'text-chevron transition-transform ' + (picking ? 'rotate-180' : '')} />
                  </span>
                </button>
              </div>
            )}
            {picking && !lines && (
              <div className="px-3.5 py-3">
                <CategoryGrid
                  hideLabel
                  groups={groups}
                  value={categoryId}
                  onChange={(id) => {
                    setCategoryId(id)
                    setPicking(false)
                  }}
                />
              </div>
            )}
            <div className={FORM_ROW}>
              <span className={FORM_ROW_LABEL}>Account</span>
              <span className="min-w-0 flex-1">
                <Picker title="Account" options={entryAccounts.map(choices.choice)} value={accountId} onChange={setAccountId}>
                  {(trigger) => (
                    <button type="button" aria-label={`Account: ${account?.label ?? ''}`} {...trigger} className={DROPDOWN_BUTTON_QUIET}>
                      {account && <CategoryIcon icon={choices.choice(account).icon ?? 'misc'} size="menu" />}
                      <span className="min-w-0 flex-1 truncate">{account?.label}</span>
                      {dropdownEnd}
                    </button>
                  )}
                </Picker>
              </span>
            </div>
          </>
        )}
        <div className={FORM_ROW}>
          <span className={FORM_ROW_LABEL}>Date</span>
          {locked ? (
            <span className="px-4 text-field">{entryDate(date, today)}</span>
          ) : (
            <span className="min-w-0 flex-1">
              <DatePicker title="Date" value={date} today={today} onChange={setDate}>
                {(trigger) => (
                  <button type="button" aria-label={`Date: ${entryDate(date, today)}`} {...trigger} className={DROPDOWN_BUTTON_QUIET}>
                    <span className="min-w-0 flex-1 truncate">{entryDate(date, today)}</span>
                    {dropdownEnd}
                  </button>
                )}
              </DatePicker>
            </span>
          )}
        </div>
      </div>

      <TransactionActions
        note={note}
        onNote={setNote}
        charge={
          transfer
            ? undefined
            : {
                onCreateRule: busy || (dirty && !canSave) ? undefined : () => void addRule(),
                tags: lines ? undefined : { value: tags, onChange: setTags },
                onSplit: () => {
                  setLines(startSplit(categoryId, amount, tags))
                  setPicking(false)
                },
                splitEditor: lines && (
                  <SplitEditor
                    transaction={t}
                    lines={lines}
                    total={total}
                    direction={direction}
                    onChange={(next) => {
                      if (next.length > 1) return setLines(next)
                      setCategoryId(next[0].categoryId)
                      setTags(next[0].tagIds)
                      setLines(null)
                      setPicking(false)
                    }}
                  />
                ),
                splitStarted: !!lines && !wasSplit,
                ignored,
                onIgnore: setIgnored,
              }
        }
        status={t.review}
        reviewed={reviewed}
        onReviewed={setReviewed}
      />

      {edits.problem && (
        <p role="alert" className="text-caption text-warning">
          Not saved: {edits.problem.message}
        </p>
      )}

      <FromYourBank transactionId={t.id} framed="card" />
      <div className="rounded-lg border border-border bg-surface px-4 py-3.5">
        <TransactionHistory transaction={t} />
      </div>
      <Button variant="danger" className="w-full" disabled={busy} onClick={remove}>
        Delete transaction
      </Button>
    </form>
  )

  return (
    <FullScreen
      open
      title="Transaction"
      onCancel={cancel}
      action={
        <Button type="submit" form={formId} variant="quiet" disabled={!canSave}>
          Save
        </Button>
      }
    >
      {body}
    </FullScreen>
  )
}
