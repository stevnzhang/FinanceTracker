import { useState } from 'react'
import { AmountInput } from '../../design/AmountInput'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { GroupedList } from '../../design/GroupedList'
import { Icon } from '../../design/Icon'
import { iconOf } from '../../design/icons'
import { DROPDOWN_BUTTON } from '../../design/Menu'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useCategories } from '../ledger/useLedger'
import { CategoryGrid } from '../quick-add/CategoryGrid'
import { TagChip } from '../tags/TagChip'
import { TagPicker } from '../tags/TagPicker'
import { useTags } from '../tags/useTags'
import { addLine, removeLine, resolve, setAmount, splitProblem, type SplitLine } from './split'
import type { Transaction } from './useTransactions'

type SplitEditorProps = {
  transaction: Transaction
  lines: SplitLine[]
  /** The whole amount in cents */
  total: number
  direction: 1 | -1
  /** Down to one line, it is an ordinary transaction again */
  onChange: (lines: SplitLine[]) => void
}

/** A line per category with its amount, what doesn't add up, and Add category; a list on desktop, the icon grid on phone */
export function SplitEditor({ transaction: t, lines, total, direction, onChange }: SplitEditorProps) {
  const desktop = useIsDesktop()
  const all = useCategories().data ?? []
  const [picking, setPicking] = useState<string | null>(null)
  const allTags = useTags().data ?? []
  const { cents } = resolve(lines, total)
  const problem = splitProblem(lines, total)

  // Archived categories are left out, unless the transaction already has one
  const had = new Set(t.lines.map((l) => l.categoryId))
  const usable = all.filter((c) => (!c.archived && !c.mergedIntoId && c.role === null) || had.has(c.id))
  const groups = [
    { label: 'Spending', income: false, categories: usable.filter((c) => c.kind === 'Expense') },
    { label: 'Income', income: true, categories: usable.filter((c) => c.kind === 'Income') },
  ]

  const set = (key: string, change: Partial<SplitLine>) => onChange(lines.map((l) => (l.key === key ? { ...l, ...change } : l)))
  const pick = (key: string, categoryId: string) => {
    set(key, { categoryId })
    setPicking(null)
  }

  return (
    <div className="flex flex-col gap-2">
      {lines.map((line, i) => {
        const category = all.find((c) => c.id === line.categoryId)
        const open = picking === line.key
        const shown = line.amount ?? (cents[i] > 0 ? (cents[i] / 100).toFixed(2) : '')
        const name = category?.name ?? 'Category'
        const tags = line.tagIds.flatMap((id) => allTags.find((x) => x.id === id) ?? [])
        return (
          <div key={line.key} className="flex flex-col gap-2">
            <div className="flex items-center gap-1.5">
              <span className="relative flex min-w-0 flex-1">
                <button
                  type="button"
                  aria-label={`Line ${i + 1} category: ${category?.name ?? 'none'}`}
                  aria-haspopup={desktop ? 'listbox' : undefined}
                  aria-expanded={open}
                  onClick={() => setPicking(open ? null : line.key)}
                  className={DROPDOWN_BUTTON + ' min-w-0'}
                >
                  {category && <CategoryIcon icon={iconOf(category)} kind={category.kind === 'Income' ? 'income' : 'expense'} size="menu" />}
                  <span className={'min-w-0 flex-1 truncate ' + (category ? '' : 'text-text-muted')}>{name}</span>
                </button>
                {open && desktop && (
                  <GroupedList
                    label="Category"
                    groups={groups.map((g) => ({
                      label: g.label,
                      income: g.income,
                      options: g.categories.map((c) => ({ value: c.id, label: c.name, icon: iconOf(c), income: g.income })),
                    }))}
                    value={line.categoryId}
                    onClose={() => setPicking(null)}
                    onPick={(id) => id && pick(line.key, id)}
                  />
                )}
              </span>
              <AmountInput
                size="field"
                aria-label={`Line ${i + 1} amount`}
                value={shown}
                // Leaving the box reports the same text, which must not change the line that takes what is left
                onChange={(amount) => amount !== shown && onChange(setAmount(lines, line.key, amount))}
                onFocus={(e) => e.currentTarget.select()}
                sign={line.opposite ? (direction < 0 ? '+' : '−') : ''}
                className="w-28 shrink-0 md:w-24"
              />
              <button
                type="button"
                aria-label={`Remove line ${i + 1}`}
                onClick={() => {
                  setPicking(null)
                  onChange(removeLine(lines, line.key))
                }}
                className="flex size-9 shrink-0 cursor-pointer items-center justify-center rounded-md text-title leading-none text-text-muted hover:bg-surface-subtle hover:text-text md:size-7"
              >
                ×
              </button>
            </div>
            {open && !desktop && <CategoryGrid hideLabel groups={groups} value={line.categoryId} onChange={(id) => pick(line.key, id)} />}
            <TagPicker value={line.tagIds} onChange={(tagIds) => set(line.key, { tagIds })} className="self-start">
              {(trigger) => (
                <span className="flex max-w-full flex-wrap items-center gap-1.5">
                  {tags.map((x) => (
                    <TagChip key={x.id} name={x.name} color={x.color} onRemove={() => set(line.key, { tagIds: line.tagIds.filter((id) => id !== x.id) })} />
                  ))}
                  <button
                    type="button"
                    aria-label={`Line ${i + 1}: add tags`}
                    {...trigger}
                    className="flex min-h-11 cursor-pointer items-center gap-1.5 rounded-md px-1 text-label text-text-muted hover:bg-surface-subtle md:min-h-7"
                  >
                    <Icon name="tag" size={16} />
                    Add tags
                  </button>
                </span>
              )}
            </TagPicker>
          </div>
        )
      })}
      <div className="flex items-center justify-between gap-2">
        <Button variant="quiet" size="small" className="-ml-2.5 shrink-0 whitespace-nowrap" onClick={() => onChange(addLine(lines, total))}>
          <Icon name="plus" size={16} />
          Add category
        </Button>
        <span aria-live="polite" className="text-label text-warning">
          {problem}
        </span>
      </div>
    </div>
  )
}
