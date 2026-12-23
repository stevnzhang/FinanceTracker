import { useState, type ReactNode } from 'react'
import { Button } from '../../design/Button'
import { Dialog } from '../../design/Dialog'
import { useAttempt } from './useCategorySettings'

type Named = { id: string; name: string }

type MergeDialogProps = {
  source: Named
  /** The one to keep, once picked */
  into: Named | undefined
  /** The main button before one is picked, such as "Pick a category" */
  pickLabel: string
  /** What moves, shown before merging */
  note: ReactNode
  /** Opens on the confirmation, for a target already named */
  confirmFirst?: boolean
  merge: (intoId: string) => Promise<void>
  onClose: () => void
  /** The choices to merge into */
  children: ReactNode
}

/** Pick the one to keep, then confirm what moves; merging can't be undone, so it always asks */
export function MergeDialog({ source, into, pickLabel, note, confirmFirst = false, merge, onClose, children }: MergeDialogProps) {
  const [confirming, setConfirming] = useState(confirmFirst)
  const { attempt, problem, busy } = useAttempt()

  const doMerge = async () => {
    if (into && (await attempt(() => merge(into.id)))) onClose()
  }

  return (
    <Dialog
      open
      onClose={onClose}
      title={confirming && into ? `Merge ${source.name} into ${into.name}?` : `Merge ${source.name} into…`}
      footer={
        confirming ? (
          <>
            <Button variant="secondary" onClick={() => setConfirming(false)}>
              Go back
            </Button>
            <Button disabled={busy} onClick={() => void doMerge()}>
              Merge
            </Button>
          </>
        ) : (
          <>
            <Button variant="secondary" onClick={onClose}>
              Cancel
            </Button>
            <Button disabled={!into} onClick={() => setConfirming(true)}>
              {into ? `Merge into ${into.name}…` : pickLabel}
            </Button>
          </>
        )
      }
    >
      {confirming && into ? (
        <div className="flex flex-col gap-3">
          <p className="text-body text-text-secondary">{note}</p>
          {problem && (
            <p role="alert" className="text-label text-warning">
              {problem}
            </p>
          )}
        </div>
      ) : (
        children
      )}
    </Dialog>
  )
}
