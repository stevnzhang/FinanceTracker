import { useEffect, useRef, type ReactNode } from 'react'
import { Icon } from '../../design/Icon'
import type { IconName } from '../../design/icons'
import { Input } from '../../design/Input'
import { FORM_ROWS } from '../../design/patterns'
import { Switch } from '../../design/Switch'
import { IgnorePicker } from '../rules/IgnorePicker'
import type { IgnoreLevel } from '../rules/useRules'
import type { ReviewStatus } from './useTransactions'

const ROW = 'flex min-h-14 w-full items-center gap-3 px-3.5 text-left text-body md:min-h-12'

const RowIcon = ({ name }: { name: IconName }) => <Icon name={name} className="text-text-muted" />

type TransactionActionsProps = {
  note: string
  onNote: (note: string) => void
  /** What only a charge has; a transfer has a note and Reviewed alone */
  charge?: {
    /** Undefined while there are changes that can't be saved */
    onCreateRule: (() => void) | undefined
    onSplit: () => void
    /** The lines of a split, shown under its row */
    splitEditor: ReactNode
    /** Just divided here, so its lines are brought into view */
    splitStarted: boolean
    ignored: IgnoreLevel
    onIgnore: (level: IgnoreLevel) => void
  }
  status: ReviewStatus
  reviewed: boolean
  onReviewed: (reviewed: boolean) => void
}

/** What you can do with a transaction, a row each: note, Create rule, Split, Ignore and Reviewed */
export function TransactionActions({ note, onNote, charge, status, reviewed, onReviewed }: TransactionActionsProps) {
  const splitRow = useRef<HTMLDivElement>(null)
  const started = charge?.splitStarted ?? false
  useEffect(() => {
    if (started) splitRow.current?.scrollIntoView({ block: 'nearest' })
  }, [started])

  return (
    <div className={FORM_ROWS}>
      <label className={ROW}>
        <RowIcon name="note" />
        <Input quiet aria-label="Note" value={note} onChange={(e) => onNote(e.target.value)} placeholder="Add note" className="-mx-3.5 min-w-0 flex-1" />
      </label>
      {charge && (
        <>
          <button type="button" disabled={!charge.onCreateRule} onClick={charge.onCreateRule} className={ROW + ' cursor-pointer disabled:cursor-not-allowed disabled:text-text-faint'}>
            <RowIcon name="rule" />
            <span className="flex-1">Create rule</span>
            <Icon name="plus" size={18} className="text-chevron" />
          </button>
          <div ref={splitRow}>
            {charge.splitEditor ? (
              <>
                <div className={ROW}>
                  <RowIcon name="split" />
                  Split
                </div>
                <div className="px-3.5 pb-3.5 md:px-1.5">{charge.splitEditor}</div>
              </>
            ) : (
              <button type="button" onClick={charge.onSplit} className={ROW + ' cursor-pointer'}>
                <RowIcon name="split" />
                <span className="flex-1">Split</span>
                <Icon name="plus" size={18} className="text-chevron" />
              </button>
            )}
          </div>
          <div className={ROW}>
            <RowIcon name="ignored" />
            <span className="shrink-0">Ignore</span>
            <span className="-mr-2 min-w-0 flex-1">
              <IgnorePicker quiet value={charge.ignored} onChange={charge.onIgnore} />
            </span>
          </div>
        </>
      )}
      <label className={ROW + ' cursor-pointer'}>
        <RowIcon name="check" />
        <span className="flex-1">
          Reviewed
          {status === 'Skipped' && !reviewed && <span className="ml-2.5 text-caption text-text-muted">Skipped</span>}
        </span>
        <Switch checked={reviewed} onChange={onReviewed} />
      </label>
    </div>
  )
}
