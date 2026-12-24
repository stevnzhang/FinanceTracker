import { useRef, useState, type FormEvent, type ReactNode } from 'react'
import { AmountInput } from '../../design/AmountInput'
import { amountValue } from '../../design/amount'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { DatePicker } from '../../design/DatePicker'
import { entryDate } from '../../design/dates'
import { Field, Input } from '../../design/Input'
import { Icon } from '../../design/Icon'
import { LoadError } from '../../design/LoadError'
import { moneyText } from '../../design/moneyText'
import { DROPDOWN_BUTTON } from '../../design/Menu'
import { Picker } from '../../design/Picker'
import { SegmentedControl } from '../../design/SegmentedControl'
import { Skeleton } from '../../design/Skeleton'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useToast } from '../../design/useToast'
import type { Account } from '../accounts/accountTypes'
import { useCategories, useFrequentPayees, usePayees, useToday } from '../ledger/useLedger'
import { CategoryGrid } from './CategoryGrid'
import { PayeeField } from './PayeeField'
import { TransferFields } from './TransferFields'
import { entryIds, payeeNamed, rememberAccount, rememberedAccount, useAccountChoices, useQuickAddActions, type Payee } from './useQuickAddData'

type Kind = 'out' | 'in' | 'move'

// The phone footer has no room for labels, so there each button is named by what it shows
function PickerField({ label, labelled, children }: { label: string; labelled: boolean; children: ReactNode }) {
  return labelled ? <Field label={label}>{children}</Field> : <>{children}</>
}

/** Spent, Received or Transfer; mounted only while Quick add is open, so each opening starts fresh */
export function QuickAddForm({ onClose }: { onClose: () => void }) {
  const today = useToday()
  const desktop = useIsDesktop()
  const toast = useToast()
  const actions = useQuickAddActions()
  const choices = useAccountChoices(today)
  const categories = useCategories()
  const payees = usePayees()
  const frequent = useFrequentPayees()
  const formRef = useRef<HTMLFormElement>(null)
  const [ids] = useState(entryIds)

  const [kind, setKind] = useState<Kind>('out')
  const [amount, setAmount] = useState('')
  const [payee, setPayee] = useState<{ name: string; id: string | null }>({ name: '', id: null })
  const [categoryId, setCategoryId] = useState<string | null>(null)
  const [filledFrom, setFilledFrom] = useState<string | null>(null)
  const [accountId, setAccountId] = useState<string | null>(null)
  const [fromId, setFromId] = useState<string | null>(null)
  const [toId, setToId] = useState<string | null>(null)
  const [date, setDate] = useState(today)
  const [note, setNote] = useState('')
  const [problem, setProblem] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const all = categories.data ?? []
  const usable = all.filter((c) => !c.archived && c.role === null)
  const spending = usable.filter((c) => c.kind === 'Expense')
  const income = usable.filter((c) => c.kind === 'Income')
  const misc = spending.find((c) => c.name === 'Misc') ?? spending[0]
  const category = all.find((c) => c.id === (categoryId ?? misc?.id))
  const groups =
    kind === 'in'
      ? [
          { label: 'Income', income: true, categories: income },
          { label: 'Spending', hint: 'Refunds and paybacks', categories: spending },
        ]
      : [{ label: 'Spending', categories: spending }]

  // Spent and Received need an account with transactions; a transfer may also touch one tracked by its balance
  const remembered = rememberedAccount()
  const entryAccounts = choices.accounts.filter((a) => a.trackedBy === 'Transactions')
  const account = entryAccounts.find((a) => a.id === (accountId ?? remembered)) ?? entryAccounts[0]
  const from = choices.accounts.find((a) => a.id === (fromId ?? remembered)) ?? entryAccounts[0]
  const to =
    choices.accounts.find((a) => a.id === toId) ??
    choices.accounts.find((a) => a.id !== from?.id && a.class === 'Liability') ??
    choices.accounts.find((a) => a.id !== from?.id)

  const value = amountValue(amount)
  const signed = value === null ? null : kind === 'out' ? -value : value
  const owed = kind === 'move' && to && from?.id !== to.id ? choices.owed(to.id) : null
  const ready =
    kind === 'move' ? !!from && !!to && from.id !== to.id : payee.name.trim() !== '' && !!account && !!category
  const canSave = value !== null && ready && !busy

  const changeKind = (k: Kind) => {
    setKind(k)
    if (k === 'out' && category?.kind === 'Income') {
      setCategoryId(null)
      setFilledFrom(null)
    }
  }
  const pickPayee = (p: Payee) => {
    setPayee({ name: p.name, id: p.id })
    const usual = usable.find((c) => c.id === p.defaultCategoryId)
    if (!usual) return
    setCategoryId(usual.id)
    setFilledFrom(p.name)
    if (usual.kind === 'Income') setKind('in')
  }
  const pickCategory = (id: string) => {
    setCategoryId(id)
    setFilledFrom(null)
  }

  const save = async (again: boolean) => {
    if (!canSave || value === null || signed === null) return
    setBusy(true)
    setProblem(null)
    try {
      const notes = note.trim() || null
      if (kind === 'move' && from && to) {
        const id = await actions.addMove({ fromAccountId: from.id, toAccountId: to.id, date, amount: value, notes }, ids.for(from.id, to.id, date, value, notes))
        rememberAccount(from.id)
        toast(`Moved ${moneyText(value)} from ${from.name} to ${to.name}`, () => actions.removeMove(id))
      } else if (account && category) {
        const name = payee.name.trim()
        const same = payeeNamed(payees.data ?? [], name)
        const entry = { accountId: account.id, date, amount: signed, payeeId: payee.id ?? same?.id ?? null, payeeName: name, categoryId: category.id, notes }
        const id = await actions.addEntry(entry, ids.for(account.id, date, signed, name, category.id, notes))
        rememberAccount(account.id)
        toast(`Added ${name} ${moneyText(signed, { signed: true })}`, () => actions.removeEntry(id))
      }
      ids.saved()
      if (!again) return onClose()
      setAmount('')
      setPayee({ name: '', id: null })
      setCategoryId(null)
      setFilledFrom(null)
      setNote('')
      formRef.current?.querySelector<HTMLInputElement>('input[inputmode="decimal"]')?.focus()
    } catch (error) {
      setProblem((error as Error).message)
    } finally {
      setBusy(false)
    }
  }
  const submit = (e: FormEvent) => {
    e.preventDefault()
    void save(false)
  }

  if (choices.failed || categories.isError)
    return (
      <LoadError
        className="pb-2"
        busy={choices.retrying || categories.isFetching}
        onRetry={() => {
          choices.retry()
          void categories.refetch()
        }}
      />
    )
  if (!choices.ready || !categories.data)
    return (
      <div className="flex flex-col gap-4">
        <Skeleton className="h-12 w-full rounded-lg md:h-11" />
        <Skeleton className="h-16 w-full rounded-lg md:h-14" />
        <Skeleton className="h-13 w-full rounded-lg md:h-11" />
        <Skeleton className="h-40 w-full rounded-lg" />
      </div>
    )
  if (entryAccounts.length === 0) return <p className="pb-2 text-body text-text-muted">Add an account on the Accounts screen first.</p>

  const choice = (a: Account | undefined) => (a ? choices.choice(a) : undefined)
  const saveLabel = value === null ? 'Save' : kind === 'move' ? `Move ${moneyText(value)}` : `Save ${moneyText(signed ?? 0, { signed: true })}`
  const payOff =
    owed === null || !to ? null : value === owed ? (
      <span className="flex shrink-0 items-center gap-1 text-label font-semibold text-accent">
        <Icon name="check" size={16} />
        Pays off {to.name}
      </span>
    ) : (
      <button
        type="button"
        onClick={() => setAmount(owed.toFixed(2))}
        className="h-11 shrink-0 cursor-pointer rounded-full border border-accent-soft bg-accent-tint px-3.5 text-label font-semibold text-accent-strong md:h-8 md:px-3"
      >
        Pay off {moneyText(owed)}
      </button>
    )

  const accountAndDate = (
    <div className="grid grid-cols-2 gap-3">
      {kind !== 'move' && (
        <PickerField label="Account" labelled={desktop}>
          <Picker title="Account" options={entryAccounts.map(choices.choice)} value={account?.id ?? null} onChange={setAccountId}>
            {(trigger) => (
              <button type="button" {...trigger} aria-label={desktop ? undefined : `Account: ${account?.label}`} className={DROPDOWN_BUTTON}>
                {account && <CategoryIcon icon={choices.choice(account).icon} size="menu" />}
                <span className="min-w-0 flex-1 truncate">{account?.label}</span>
                <span aria-hidden="true" className="text-caption text-text-faint">
                  ▾
                </span>
              </button>
            )}
          </Picker>
        </PickerField>
      )}
      <div className={kind === 'move' ? 'col-span-2' : ''}>
        <PickerField label="Date" labelled={desktop}>
          <DatePicker title="Date" value={date} today={today} onChange={setDate} align={kind === 'move' ? 'start' : 'end'}>
            {(trigger) => (
              <button type="button" {...trigger} aria-label={desktop ? undefined : `Date: ${entryDate(date, today)}`} className={DROPDOWN_BUTTON}>
                <span className="min-w-0 flex-1 truncate">{entryDate(date, today)}</span>
                <span aria-hidden="true" className="text-caption text-text-faint">
                  ▾
                </span>
              </button>
            )}
          </DatePicker>
        </PickerField>
      </div>
    </div>
  )

  return (
    <form ref={formRef} onSubmit={submit} className="flex flex-auto flex-col gap-4">
      <SegmentedControl
        label="Kind"
        options={[
          { value: 'out', label: 'Spent' },
          { value: 'in', label: 'Received' },
          { value: 'move', label: 'Transfer' },
        ]}
        value={kind}
        onChange={changeKind}
      />
      <Field label="Amount">
        <AmountInput data-autofocus value={amount} onChange={setAmount} sign={kind === 'out' ? '−' : kind === 'in' ? '+' : ''} suffix={payOff} />
      </Field>

      {kind === 'move' ? (
        <TransferFields
          options={choices.accounts.map(choices.choice)}
          from={choice(from)}
          to={choice(to)}
          onFrom={setFromId}
          onTo={setToId}
          onSwap={
            from && to
              ? () => {
                  setFromId(to.id)
                  setToId(from.id)
                }
              : undefined
          }
        />
      ) : (
        <>
          <PayeeField
            value={payee}
            onType={(name) => setPayee({ name, id: null })}
            onPick={pickPayee}
            payees={payees.data ?? []}
            // Under Spent, an income payee would only take a slot
            frequent={(frequent.data ?? []).filter((p) => kind !== 'out' || !income.some((c) => c.id === p.defaultCategoryId))}
            categoryName={(id) => usable.find((c) => c.id === id)?.name}
            desktop={desktop}
          />
          <CategoryGrid groups={groups} value={category?.id ?? null} onChange={pickCategory} hint={filledFrom ? `Filled from ${filledFrom}` : undefined} />
        </>
      )}

      {desktop && accountAndDate}
      <Field label="Note">
        <Input value={note} onChange={(e) => setNote(e.target.value)} placeholder="Optional" />
      </Field>

      {problem && (
        <p role="alert" className="text-caption text-warning">
          {problem}
        </p>
      )}

      {/* Pinned to the sheet's bottom edge, over the sheet's own bottom padding, so Save is always in view */}
      <div className="sticky -bottom-6 -mx-5 mt-auto -mb-6 border-t border-divider bg-surface px-5 pt-3 pb-6 md:-mx-6 md:px-6 md:pt-4">
        <div className="hidden justify-between md:flex">
          <Button variant="secondary" disabled={!canSave} onClick={() => void save(true)}>
            Save &amp; add another
          </Button>
          <Button type="submit" disabled={!canSave}>
            Save
          </Button>
        </div>
        {!desktop && (
          <div className="flex flex-col gap-3">
            {accountAndDate}
            <Button type="submit" size="large" disabled={!canSave}>
              {saveLabel}
            </Button>
          </div>
        )}
      </div>
    </form>
  )
}
