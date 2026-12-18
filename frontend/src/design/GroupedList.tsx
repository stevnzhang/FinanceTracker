import { Fragment, useEffect, useId, useState, type KeyboardEvent } from 'react'
import type { IconName } from './icons'
import { MenuOption } from './Menu'
import { Popover } from './Popover'

export type GroupOption<T extends string> = { value: T; label: string; icon?: IconName; income?: boolean; transfer?: boolean }

/** A run of options under a thin line, with an optional label (income labels are green) */
export type OptionGroup<T extends string> = { label?: string; income?: boolean; options: GroupOption<T>[] }

type GroupedListProps<T extends string> = {
  label: string
  /** A first row that stands for no choice, such as "All months" */
  allLabel?: string
  groups: OptionGroup<T>[]
  value: T | null
  onPick: (value: T | null) => void
  onClose: () => void
  /** Which edge of the trigger the list lines up with; end for a trigger at the right edge of the page */
  align?: 'start' | 'end'
}

/** A desktop dropdown list in groups, as the filter and category menus: arrow keys move through every row, Enter picks, Esc or a click outside closes */
export function GroupedList<T extends string>({ label, allLabel, groups, value, onPick, onClose, align = 'start' }: GroupedListProps<T>) {
  const listId = useId()
  const rows: (T | null)[] = [...(allLabel ? [null] : []), ...groups.flatMap((g) => g.options.map((o) => o.value))]
  const [active, setActive] = useState(() => Math.max(0, rows.indexOf(value)))
  useEffect(() => {
    document.getElementById(`${listId}-${active}`)?.scrollIntoView({ block: 'nearest' })
  }, [listId, active])

  const keys = (e: KeyboardEvent) => {
    const moves: Record<string, number> = { ArrowDown: 1, ArrowUp: -1 }
    if (e.key in moves) setActive((i) => (i + moves[e.key] + rows.length) % rows.length)
    else if (e.key === 'Enter' && active < rows.length) onPick(rows[active])
    else if (e.key === 'Escape' || e.key === 'Tab') onClose()
    else return
    if (e.key !== 'Tab') e.preventDefault()
    e.stopPropagation()
  }

  const option = (v: T | null, text: string, extra: { icon?: IconName; income?: boolean; transfer?: boolean } = {}) => {
    const i = rows.indexOf(v)
    return (
      <MenuOption
        key={v ?? ''}
        id={`${listId}-${i}`}
        label={text}
        icon={extra.icon}
        iconKind={extra.income ? 'income' : extra.transfer ? 'transfer' : 'expense'}
        selected={v === value}
        active={i === active}
        onSelect={() => onPick(v)}
      />
    )
  }

  return (
    <Popover role="listbox" label={label} align={align} width="w-60 overflow-y-auto" onClose={onClose} onKeyDown={keys} activeDescendant={`${listId}-${active}`}>
      {allLabel && option(null, allLabel)}
      {groups.map((g, gi) => (
        <Fragment key={g.label ?? gi}>
          {(allLabel || gi > 0) && <span aria-hidden="true" className="mx-1 my-1 shrink-0 border-t border-divider" />}
          {g.label && <span className={'shrink-0 px-2.5 py-1 text-micro font-semibold ' + (g.income ? 'text-accent' : 'text-text-muted')}>{g.label}</span>}
          {g.options.map((o) => option(o.value, o.label, o))}
        </Fragment>
      ))}
    </Popover>
  )
}
