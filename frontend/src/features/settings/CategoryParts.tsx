import { useState } from 'react'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { Dialog } from '../../design/Dialog'
import { CATEGORY_ICONS, type IconName } from '../../design/icons'
import { CategoryGrid } from '../quick-add/CategoryGrid'
import { useAttempt, type Category } from './useCategorySettings'

/** Runs a change and shows its error; true when it worked */
export type Run = (change: () => Promise<void>) => Promise<boolean>

/** The round icons a category can have; the chosen one is solid green */
export function IconChoices({ value, onPick }: { value: string; onPick: (icon: IconName) => void }) {
  return (
    <div role="group" aria-label="Icon" className="flex flex-wrap gap-1.5">
      {CATEGORY_ICONS.map((name) => (
        <button
          key={name}
          type="button"
          aria-label={name}
          aria-pressed={name === value}
          title={name}
          onClick={() => onPick(name)}
          className="cursor-pointer rounded-full"
        >
          <CategoryIcon icon={name} selected={name === value} size="menu" />
        </button>
      ))}
    </div>
  )
}

type MergeProps = { source: Category; categories: Category[]; merge: (intoId: string) => Promise<void>; onClose: () => void }

/** Pick the category to keep, then confirm what moves; merging can't be undone, so it always asks */
export function MergeCategoryDialog({ source, categories, merge, onClose }: MergeProps) {
  const [intoId, setIntoId] = useState<string | null>(null)
  const [confirming, setConfirming] = useState(false)
  const { attempt, problem, busy } = useAttempt()
  const into = categories.find((c) => c.id === intoId)
  const targets = categories.filter((c) => !c.archived && c.kind === source.kind && c.id !== source.id)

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
              {into ? `Merge into ${into.name}…` : 'Pick a category'}
            </Button>
          </>
        )
      }
    >
      {confirming && into ? (
        <div className="flex flex-col gap-3">
          <p className="text-body text-text-secondary">
            All {source.name} transactions move to {into.name}, and {source.name} is archived.
            Payees that used {source.name} switch to {into.name}. This can't be undone.
          </p>
          {problem && (
            <p role="alert" className="text-label text-warning">
              {problem}
            </p>
          )}
        </div>
      ) : (
        <div className="flex flex-col gap-4">
          <p className="text-body text-text-secondary">Pick the category to keep. {source.name} moves into it.</p>
          <CategoryGrid groups={[{ categories: targets }]} value={intoId} onChange={setIntoId} hideLabel />
        </div>
      )}
    </Dialog>
  )
}
