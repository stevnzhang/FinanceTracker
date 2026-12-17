import { useId } from 'react'
import { CategoryIcon } from '../../design/CategoryIcon'
import { ICONS, type IconName } from '../../design/icons'
import type { Category } from './useQuickAddData'

type CategoryGridProps = {
  /** Income groups get their label in the income color; a group with no label has none */
  groups: { label?: string; hint?: string; income?: boolean; categories: Category[] }[]
  value: string | null
  onChange: (id: string) => void
  /** Shown beside the label, such as "Filled from Uber" */
  hint?: string
  /** Leaves out the Category label, where the row that opens the grid already says it */
  hideLabel?: boolean
}

/** Round icons with the name below; four to a row, so names have room; a long one wraps rather than being cut off */
export function CategoryGrid({ groups, value, onChange, hint, hideLabel = false }: CategoryGridProps) {
  const labelId = useId()

  return (
    <div role="group" aria-labelledby={hideLabel ? undefined : labelId} aria-label={hideLabel ? 'Category' : undefined} className="flex flex-col gap-2">
      {!hideLabel && (
        <span className="flex justify-between gap-2 text-label font-medium text-text-muted">
          <span id={labelId}>Category</span>
          {hint && <span className="text-caption font-normal text-accent">{hint}</span>}
        </span>
      )}
      {groups.map((g, i) => (
        <div key={g.label ?? i} className={'flex flex-col gap-2.5 ' + (i > 0 ? 'mt-3' : '')}>
          {groups.length > 1 && g.label && (
            <span className="flex items-center gap-2 text-caption">
              <span className={g.income ? 'text-accent' : 'text-text-muted'}>
                {g.label}
                {g.hint && ` · ${g.hint}`}
              </span>
              <span aria-hidden="true" className="flex-1 border-t border-border" />
            </span>
          )}
          <div className="grid grid-cols-4 gap-x-1 gap-y-2.5">
            {g.categories.map((c) => {
              const on = c.id === value
              return (
                <button
                  key={c.id}
                  type="button"
                  aria-pressed={on}
                  onClick={() => onChange(c.id)}
                  data-tooltip={c.name}
                  className="flex min-w-0 cursor-pointer flex-col items-center gap-1.5"
                >
                  <CategoryIcon icon={iconOf(c)} selected={on} size="picker" />
                  <span className={'w-full text-center text-caption break-words ' + (on ? 'font-semibold text-accent-strong' : 'text-text-secondary')}>
                    {c.name}
                  </span>
                </button>
              )
            })}
          </div>
        </div>
      ))}
    </div>
  )
}

const iconOf = (c: Category): IconName => (c.icon in ICONS ? (c.icon as IconName) : 'misc')
