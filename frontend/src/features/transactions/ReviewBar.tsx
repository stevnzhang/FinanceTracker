import { useState } from 'react'
import { Button } from '../../design/Button'
import { SELECTION_BAR } from '../../design/patterns'
import { TagPicker } from '../tags/TagPicker'
import type { ReviewStatus } from './useTransactions'

type ReviewBarProps = {
  count: number
  busy: boolean
  onMark: (status: ReviewStatus) => void
  onAddTags: (tagIds: string[]) => void
  onClear: () => void
}

/** Desktop: marks or tags every ticked row at once */
export function ReviewBar({ count, busy, onMark, onAddTags, onClear }: ReviewBarProps) {
  const [tags, setTags] = useState<string[]>([])
  return (
    <section aria-label="Selected transactions" className={SELECTION_BAR}>
      <span className="flex-1 text-body font-semibold whitespace-nowrap">{count.toLocaleString('en-US')} selected</span>
      <Button variant="quiet" onClick={onClear}>
        Clear
      </Button>
      <TagPicker
        value={tags}
        onChange={setTags}
        submit={{
          label: 'Add',
          onSubmit: () => {
            onAddTags(tags)
            setTags([])
          },
        }}
      >
        {(trigger) => (
          <Button variant="secondary" disabled={busy} {...trigger}>
            Add tags
          </Button>
        )}
      </TagPicker>
      <Button variant="secondary" disabled={busy} onClick={() => onMark('Skipped')}>
        Skip
      </Button>
      <Button variant="secondary" disabled={busy} onClick={() => onMark('Unreviewed')}>
        Mark unreviewed
      </Button>
      <Button disabled={busy} onClick={() => onMark('Reviewed')}>
        Mark reviewed
      </Button>
    </section>
  )
}
