import { useState } from 'react'
import { CategoryIcon } from '../../design/CategoryIcon'
import { CATEGORY_ICONS, type IconName } from '../../design/icons'
import { CategoryGrid } from '../quick-add/CategoryGrid'
import { MergeDialog } from './MergeDialog'
import type { Category } from './useCategorySettings'

/** Runs a change and shows its error; true when it worked */
export type Run = (change: () => Promise<void>) => Promise<boolean>

/** The round icons a category can have; the chosen one is solid green */
export function IconChoices({ value, onPick }: { value: string; onPick: (icon: IconName) => void }) {
  return (
    <div role="group" aria-label="Icon" className="flex flex-wrap gap-0.5 md:gap-1.5">
      {CATEGORY_ICONS.map((name) => (
        <button
          key={name}
          type="button"
          aria-label={name}
          aria-pressed={name === value}
          data-tooltip={name}
          onClick={() => onPick(name)}
          className="flex size-11 cursor-pointer items-center justify-center rounded-full md:size-auto"
        >
          <CategoryIcon icon={name} selected={name === value} size="menu" />
        </button>
      ))}
    </div>
  )
}

type MergeProps = { source: Category; categories: Category[]; merge: (intoId: string) => Promise<void>; onClose: () => void }

/** Pick the category to keep, then confirm what moves */
export function MergeCategoryDialog({ source, categories, merge, onClose }: MergeProps) {
  const [intoId, setIntoId] = useState<string | null>(null)
  const into = categories.find((c) => c.id === intoId)
  const targets = categories.filter((c) => !c.archived && c.kind === source.kind && c.id !== source.id)

  return (
    <MergeDialog
      source={source}
      into={into}
      pickLabel="Pick a category"
      note={
        into &&
        `All ${source.name} transactions move to ${into.name}, and ${source.name} is archived. Payees that used ${source.name} switch to ${into.name}. This can't be undone.`
      }
      merge={merge}
      onClose={onClose}
    >
      <div className="flex flex-col gap-4">
        <p className="text-body text-text-secondary">Pick the category to keep. {source.name} moves into it.</p>
        <CategoryGrid groups={[{ categories: targets }]} value={intoId} onChange={setIntoId} hideLabel />
      </div>
    </MergeDialog>
  )
}
