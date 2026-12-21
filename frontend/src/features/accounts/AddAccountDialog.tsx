import { useState, type FormEvent } from 'react'
import { AmountInput } from '../../design/AmountInput'
import { finishedAmount } from '../../design/amount'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { Checkbox } from '../../design/Checkbox'
import { DatePicker } from '../../design/DatePicker'
import { entryDate } from '../../design/dates'
import { Dialog } from '../../design/Dialog'
import { Field, Input } from '../../design/Input'
import { DROPDOWN_BUTTON } from '../../design/Menu'
import { SegmentedControl } from '../../design/SegmentedControl'
import { useToast } from '../../design/useToast'
import { useToday } from '../ledger/useLedger'
import { TYPE_CHOICES, typeIcon, typeLabel, type TypeChoice } from './accountTypes'
import { RefusedError } from '../ledger/apiResult'
import { useAccountActions } from './useAccountData'

type AddAccountDialogProps = { open: boolean; onClose: () => void; onAdded: (id: string) => void }

export function AddAccountDialog({ open, onClose, onAdded }: AddAccountDialogProps) {
  return (
    <Dialog open={open} onClose={onClose} title="Add account">
      <AddAccountForm onClose={onClose} onAdded={onAdded} />
    </Dialog>
  )
}

/** Mounted only while the dialog is open, so every opening starts blank */
function AddAccountForm({ onClose, onAdded }: Omit<AddAccountDialogProps, 'open'>) {
  const today = useToday()
  const actions = useAccountActions()
  const toast = useToast()
  const [choice, setChoice] = useState<TypeChoice>(TYPE_CHOICES[0])
  const [owe, setOwe] = useState(false)
  const [name, setName] = useState('')
  const [lastFour, setLastFour] = useState('')
  const [bank, setBank] = useState('')
  const [amount, setAmount] = useState('')
  const [date, setDate] = useState(today)
  const [saving, setSaving] = useState<boolean | null>(null)
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [busy, setBusy] = useState(false)

  const owes = choice.class === null ? owe : choice.class === 'Liability'
  const tracked = choice.trackedBy === 'Transactions'
  const countsAsSaving = saving ?? choice.countsAsSaving
  const opening = Number(finishedAmount(amount))
  const canAdd = name.trim() !== '' && (!tracked || (amount !== '' && Number.isFinite(opening))) && !busy

  const pick = (c: TypeChoice) => {
    setChoice(c)
    setSaving(null)
  }

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    if (!canAdd) return
    setBusy(true)
    const id = crypto.randomUUID()
    try {
      await actions.create({
        id,
        name: name.trim(),
        type: choice.type,
        class: owes ? 'Liability' : 'Asset',
        institution: bank.trim() || null,
        currency: 'USD',
        countsAsSaving,
        manualOnly: false,
        trackedBy: choice.trackedBy,
        // A card's balance is typed as what is owed and stored as negative
        openingBalance: tracked ? (owes ? -opening : opening) : null,
        openingDate: tracked ? date : null,
        lastFour: lastFour || null,
      })
      onAdded(id)
      onClose()
      toast(`Added ${name.trim()}`, () => void actions.remove(id))
    } catch (error) {
      setErrors(error instanceof RefusedError ? error.errors : { form: [(error as Error).message] })
      setBusy(false)
    }
  }

  const otherErrors = Object.entries(errors)
    .filter(([field]) => field !== 'name' && field !== 'lastFour')
    .flatMap(([, messages]) => messages)

  return (
    <form onSubmit={submit} className="flex flex-col gap-4">
      <fieldset className="flex flex-col gap-2">
        <legend className="mb-2 text-label font-medium text-text-muted">Type</legend>
        <div className="grid grid-cols-4 gap-x-1 gap-y-2.5">
          {TYPE_CHOICES.map((c) => {
            const on = c.type === choice.type
            return (
              <button
                key={c.type}
                type="button"
                aria-pressed={on}
                onClick={() => pick(c)}
                className="flex cursor-pointer flex-col items-center gap-1.5"
              >
                <CategoryIcon icon={typeIcon(c.type)} selected={on} size="picker" />
                <span className={'text-center text-caption break-words ' + (on ? 'font-semibold text-accent-strong' : 'text-text-secondary')}>
                  {typeLabel(c.type)}
                </span>
              </button>
            )
          })}
        </div>
      </fieldset>

      {choice.class === null && (
        <SegmentedControl
          label="Is this money you have or money you owe"
          options={[
            { value: 'have', label: 'Money I have' },
            { value: 'owe', label: 'Money I owe' },
          ]}
          value={owe ? 'owe' : 'have'}
          onChange={(v) => setOwe(v === 'owe')}
        />
      )}

      <Field label="Name" error={errors.name?.[0]}>
        <Input value={name} onChange={(e) => setName(e.target.value)} placeholder={choice.placeholder} data-autofocus />
      </Field>

      <div className="grid grid-cols-3 gap-3">
        <Field label="Last 4 digits" error={errors.lastFour?.[0]}>
          <Input
            inputMode="numeric"
            value={lastFour}
            onChange={(e) => setLastFour(e.target.value.replace(/[^0-9]/g, '').slice(0, 4))}
            placeholder="Optional"
          />
        </Field>
        <div className="col-span-2">
          <Field label="Bank">
            <Input value={bank} onChange={(e) => setBank(e.target.value)} placeholder="Optional, e.g. Chase" />
          </Field>
        </div>
      </div>

      {tracked ? (
        <div className="flex flex-col gap-1.5">
          <div className="grid grid-cols-2 gap-3 md:grid-cols-5">
            <div className="md:col-span-3">
              <Field label={owes ? 'Amount owed' : 'Balance'}>
                <AmountInput value={amount} onChange={setAmount} size="field" />
              </Field>
            </div>
            <div className="md:col-span-2">
              <Field label="On">
                <DatePicker title="Balance on" value={date} today={today} max={today} onChange={setDate} align="end">
                  {(trigger) => (
                    <button type="button" {...trigger} className={DROPDOWN_BUTTON}>
                      {entryDate(date, today)}
                    </button>
                  )}
                </DatePicker>
              </Field>
            </div>
          </div>
          <span className="text-caption text-text-muted">
            {owes ? 'What you owe that day; 0 if paid off.' : choice.type === 'Cash' ? 'What you have that day.' : 'What your bank shows that day.'}
          </span>
        </div>
      ) : (
        <p className="rounded-lg bg-surface-subtle px-3.5 py-3 text-label text-text-secondary">
          {typeLabel(choice.type)} is tracked by its balance later. Moves into it count as saved.
        </p>
      )}

      <label className="flex cursor-pointer items-start gap-2.5">
        <Checkbox checked={countsAsSaving} onChange={setSaving} className="mt-0.5" />
        <span className="flex flex-col gap-0.5">
          <span className="text-body">Counts as saving</span>
          <span className="text-caption text-text-muted">Moves into it count as saved</span>
        </span>
      </label>

      {otherErrors.length > 0 && <p className="text-caption text-warning">{otherErrors.join(' ')}</p>}

      <div className="flex justify-end gap-2 border-t border-divider pt-4">
        <Button variant="secondary" onClick={onClose}>
          Cancel
        </Button>
        <Button type="submit" disabled={!canAdd}>
          Add account
        </Button>
      </div>
    </form>
  )
}
