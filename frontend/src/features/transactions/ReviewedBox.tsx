import { Checkbox } from '../../design/Checkbox'
import type { ReviewStatus } from './useTransactions'

type ReviewedBoxProps = { status: ReviewStatus; checked: boolean; onChange: (reviewed: boolean) => void; className?: string }

/** Whether you have looked at the transaction, with Skipped said beside it */
export function ReviewedBox({ status, checked, onChange, className = '' }: ReviewedBoxProps) {
  return (
    <label className={'flex min-h-9 cursor-pointer items-center gap-2.5 text-body ' + className}>
      <Checkbox checked={checked} onChange={onChange} />
      Reviewed
      {status === 'Skipped' && !checked && <span className="text-caption text-text-muted">Skipped</span>}
    </label>
  )
}
