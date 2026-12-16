import { useState } from 'react'
import { GroupedList, type OptionGroup } from './GroupedList'

export type FilterGroup<T extends string> = OptionGroup<T>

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
      {open && <GroupedList label={label} allLabel={allLabel} groups={groups} value={value} onPick={pick} onClose={() => setOpen(false)} />}
    </span>
  )
}
