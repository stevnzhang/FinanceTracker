import { useState } from 'react'
import { finishedAmount, typedAmount } from '../../design/amount'
import { AmountInput } from '../../design/AmountInput'
import { Button } from '../../design/Button'
import { Dialog } from '../../design/Dialog'
import { useToday } from '../ledger/useLedger'
import { useAttempt } from '../settings/useCategorySettings'
import { SpendingHistory } from './SpendingHistory'
import type { Part } from './useBudget'

export type AmountEdit = {
  title: string
  /** What is budgeted now, or null */
  amount: number | null
  /** Whose past months show under the amount */
  of: Part
  /** The button that takes the amount away, such as "Remove budget" */
  removeLabel?: string
  save: (amount: number | null) => Promise<void>
}

/** One budgeted amount in a sheet on phones and a dialog on desktop */
export function AmountDialog({ edit, onClose }: { edit: AmountEdit; onClose: () => void }) {
  const today = useToday()
  const [text, setText] = useState(edit.amount?.toFixed(2) ?? '')
  const { attempt, problem, busy } = useAttempt()
  const save = async (amount: number | null) => {
    if (await attempt(() => edit.save(amount))) onClose()
  }

  return (
    <Dialog open onClose={onClose} title={edit.title}>
      <form
        className="flex flex-col gap-3"
        onSubmit={(e) => {
          e.preventDefault()
          if (text !== '') void save(Number(finishedAmount(typedAmount(text))))
        }}
      >
        <AmountInput aria-label={edit.title} size="field" value={text} onChange={setText} data-autofocus />
        <SpendingHistory of={edit.of} today={today} />
        {problem && (
          <p role="alert" className="text-label text-warning">
            {problem}
          </p>
        )}
        <Button type="submit" size="large" disabled={busy || text === ''}>
          Save
        </Button>
        {edit.removeLabel && (
          <Button variant="warning" size="large" disabled={busy} onClick={() => void save(null)}>
            {edit.removeLabel}
          </Button>
        )}
      </form>
    </Dialog>
  )
}
