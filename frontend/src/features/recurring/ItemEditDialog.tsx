import { useState } from 'react'
import { AmountInput } from '../../design/AmountInput'
import { Button } from '../../design/Button'
import { DatePicker } from '../../design/DatePicker'
import { addDays, entryDate } from '../../design/dates'
import { Dialog } from '../../design/Dialog'
import { Field } from '../../design/Input'
import { DROPDOWN_BUTTON } from '../../design/Menu'
import { Picker, type PickerOption } from '../../design/Picker'
import { RefusedError } from '../ledger/apiResult'
import { useCategories, useToday } from '../ledger/useLedger'
import {
  FREQUENCY_LABELS,
  TYPE_LABELS,
  useRecurringActions,
  type Frequency,
  type Item,
  type ItemChanges,
  type ItemType,
} from './useRecurring'

const options = <T extends string>(labels: Record<T, string>) => (Object.keys(labels) as T[]).map((value) => ({ value, label: labels[value] }))

/** What is expected of an item: type, category, how often, next amount and date */
export function ItemEditDialog({ item, onClose }: { item: Item | null; onClose: () => void }) {
  return (
    <Dialog open={item !== null} onClose={onClose} title={item?.name ?? ''}>
      {item && <EditForm key={item.key} item={item} onDone={onClose} />}
    </Dialog>
  )
}

function Choice<T extends string>({ label, list, value, onChange }: { label: string; list: PickerOption<T>[]; value: T | null; onChange: (v: T) => void }) {
  return (
    <div className="flex flex-col gap-1.5 text-label font-medium text-text-muted">
      {label}
      <Picker title={label} options={list} value={value} onChange={onChange}>
        {(trigger) => (
          <button type="button" aria-label={label} className={DROPDOWN_BUTTON} {...trigger}>
            <span className="min-w-0 flex-1 truncate">{list.find((o) => o.value === value)?.label ?? 'Uncategorized'}</span>
            <span aria-hidden="true" className="text-caption text-text-faint">
              ▾
            </span>
          </button>
        )}
      </Picker>
    </div>
  )
}

/** Only what was changed is saved, so the rest keeps following the charges */
function EditForm({ item, onDone }: { item: Item; onDone: () => void }) {
  const today = useToday()
  const categories = useCategories().data ?? []
  const actions = useRecurringActions()
  const [type, setType] = useState<ItemType>(item.type)
  const [categoryId, setCategoryId] = useState(item.categoryId)
  const [frequency, setFrequency] = useState<Frequency>(item.frequency)
  const shownAmount = Math.abs(item.amount).toFixed(2)
  const [amount, setAmount] = useState(shownAmount)
  const [nextDate, setNextDate] = useState(item.nextDate)
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [failed, setFailed] = useState('')
  const [saving, setSaving] = useState(false)

  const save = async () => {
    const changes: ItemChanges = {
      type: type === item.type ? null : type,
      categoryId: categoryId === item.categoryId ? null : categoryId,
      frequency: frequency === item.frequency ? null : frequency,
      amount: amount === shownAmount ? null : Number(amount.replaceAll(',', '')),
      nextDate: nextDate === item.nextDate ? null : nextDate,
    }
    if (Object.values(changes).every((v) => v === null)) return onDone()
    setSaving(true)
    try {
      await actions.edit(item.key, changes)
      onDone()
    } catch (e) {
      if (e instanceof RefusedError) setErrors(e.errors)
      else setFailed((e as Error).message)
      setSaving(false)
    }
  }

  return (
    <form
      className="flex flex-col gap-4"
      onSubmit={(e) => {
        e.preventDefault()
        void save()
      }}
    >
      <Choice<ItemType> label="Type" list={options<ItemType>(TYPE_LABELS)} value={type} onChange={setType} />
      {!item.transferAccountId && (
        <Choice
          label="Category"
          list={categories.filter((c) => (c.role === null && !c.archived) || c.id === categoryId).map((c) => ({ value: c.id, label: c.name }))}
          value={categoryId}
          onChange={setCategoryId}
        />
      )}
      <Choice<Frequency> label="How often" list={options<Frequency>(FREQUENCY_LABELS)} value={frequency} onChange={setFrequency} />
      <Field label="Next amount" error={errors.amount?.[0]}>
        <AmountInput size="field" value={amount} onChange={setAmount} />
      </Field>
      <div className="flex flex-col gap-1.5 text-label font-medium text-text-muted">
        Next date
        <DatePicker title="Next date" value={nextDate} today={today} onChange={setNextDate}>
          {(trigger) => (
            <button type="button" aria-label="Next date" className={DROPDOWN_BUTTON} {...trigger}>
              {entryDate(nextDate, today, { short: nextDate === addDays(today, -1) || nextDate === today })}
            </button>
          )}
        </DatePicker>
        {errors.nextDate && <span className="text-caption font-normal text-warning">{errors.nextDate[0]}</span>}
      </div>
      {failed && <span className="text-label text-warning">{failed}</span>}
      <div className="flex justify-end gap-2">
        <Button variant="secondary" onClick={onDone}>
          Cancel
        </Button>
        <Button type="submit" disabled={saving}>
          Save
        </Button>
      </div>
    </form>
  )
}
