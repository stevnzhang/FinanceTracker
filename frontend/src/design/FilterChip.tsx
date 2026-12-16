import { Fragment, useEffect, useId, useState, type KeyboardEvent } from 'react'
import type { IconName } from './icons'
import { MenuOption } from './Menu'
import { Popover } from './Popover'

export type FilterOption<T extends string> = { value: T; label: string; icon?: IconName; income?: boolean }

/** A run of options under a thin line, with an optional label (income labels are green) */
export type FilterGroup<T extends string> = { label?: string; income?: boolean; options: FilterOption<T>[] }

type FilterChipProps<T extends string> = {
  /** What the chip filters, such as "Month" */
  label: string
  /** The first row, which clears this filter, such as "All months" */
  allLabel: string
  /** Shown in the chip when nothing is chosen, such as "All" */
  allShort?: string
  groups: FilterGroup<T>[]
  value: T | null
  onChange: (value: T | null) => void
  disabled?: boolean
}

/** Desktop list filter: a pill reading "Month: All months" that opens its choices in a panel; green while it narrows the list */
export function FilterChip<T extends string>({ label, allLabel, allShort, groups, value, onChange, disabled = false }: FilterChipProps<T>) {
  const [open, setOpen] = useState(false)
  const chosen = groups.flatMap((g) => g.options).find((o) => o.value === value)
  const on = chosen !== undefined && !disabled
  const pick = (v: T | null) => {
    onChange(v)
    setOpen(false)
  }

  return (
    <span className="relative flex">
      <button
        type="button"
        aria-haspopup="listbox"
        aria-expanded={open}
        disabled={disabled}
        onClick={() => setOpen(!open)}
        className={
          'flex h-8.5 cursor-pointer items-center gap-1 rounded-full border px-3 text-label whitespace-nowrap disabled:cursor-default ' +
          (disabled
            ? 'border-border bg-surface-hover text-text-faint'
            : on
              ? 'border-accent bg-accent-tint font-medium text-accent-strong'
              : 'border-border-control bg-surface text-text')
        }
      >
        <span className={disabled ? '' : 'font-normal text-text-muted'}>{label}:</span>
        {chosen?.label ?? allShort ?? allLabel}
      </button>
      {open && <FilterList label={label} allLabel={allLabel} groups={groups} value={value} onPick={pick} onClose={() => setOpen(false)} />}
    </span>
  )
}

type FilterListProps<T extends string> = {
  label: string
  allLabel: string
  groups: FilterGroup<T>[]
  value: T | null
  onPick: (value: T | null) => void
  onClose: () => void
}

/** Arrow keys move through every row, Enter picks, Esc or a click outside closes */
function FilterList<T extends string>({ label, allLabel, groups, value, onPick, onClose }: FilterListProps<T>) {
  const listId = useId()
  const rows: (T | null)[] = [null, ...groups.flatMap((g) => g.options.map((o) => o.value))]
  const [active, setActive] = useState(() => Math.max(0, rows.indexOf(value)))
  useEffect(() => {
    document.getElementById(`${listId}-${active}`)?.scrollIntoView({ block: 'nearest' })
  }, [listId, active])

  const keys = (e: KeyboardEvent) => {
    const moves: Record<string, number> = { ArrowDown: 1, ArrowUp: -1 }
    if (e.key in moves) setActive((i) => (i + moves[e.key] + rows.length) % rows.length)
    else if (e.key === 'Enter') onPick(rows[active])
    else if (e.key === 'Escape' || e.key === 'Tab') onClose()
    else return
    if (e.key !== 'Tab') e.preventDefault()
    e.stopPropagation()
  }

  const option = (v: T | null, text: string, extra: { icon?: IconName; income?: boolean } = {}) => {
    const i = rows.indexOf(v)
    return (
      <MenuOption
        key={v ?? ''}
        id={`${listId}-${i}`}
        label={text}
        icon={extra.icon}
        iconKind={extra.income ? 'income' : 'expense'}
        selected={v === value}
        active={i === active}
        onSelect={() => onPick(v)}
      />
    )
  }

  return (
    <Popover role="listbox" label={label} align="start" width="w-60 overflow-y-auto" onClose={onClose} onKeyDown={keys} activeDescendant={`${listId}-${active}`}>
      {option(null, allLabel)}
      {groups.map((g, gi) => (
        <Fragment key={g.label ?? gi}>
          <span aria-hidden="true" className="mx-1 my-1 shrink-0 border-t border-divider" />
          {g.label && <span className={'shrink-0 px-2.5 py-1 text-micro font-semibold ' + (g.income ? 'text-accent' : 'text-text-muted')}>{g.label}</span>}
          {g.options.map((o) => option(o.value, o.label, o))}
        </Fragment>
      ))}
    </Popover>
  )
}
