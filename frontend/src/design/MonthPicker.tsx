import { useCallback, useRef, useState, type KeyboardEvent } from 'react'
import { Button } from './Button'
import { MonthButton } from './DatePicker'
import { addMonths, monthLabel, monthName } from './dates'
import { Dialog } from './Dialog'
import { Icon } from './Icon'
import { Popover } from './Popover'
import { useIsDesktop } from './useIsDesktop'

type MonthPickerProps = {
  /** The chosen month, yyyy-mm */
  value: string
  /** The first and last month that can be picked */
  min: string
  max: string
  onChange: (month: string) => void
}

/** A month between ‹ and ›; its name opens a year of months, under it on desktop and in a sheet on phones; the arrows never move, whatever the name's length */
export function MonthPicker({ value, min, max, onChange }: MonthPickerProps) {
  const desktop = useIsDesktop()
  const [open, setOpen] = useState(false)
  const trigger = useRef<HTMLButtonElement>(null)
  const close = useCallback(() => setOpen(false), [])
  const step = (months: number) => onChange(addMonths(`${value}-01`, months).slice(0, 7))
  const pick = (month: string) => {
    onChange(month)
    setOpen(false)
    trigger.current?.focus()
  }
  // Esc closes only the picker, and gives the focus back to its button
  const escape = (e: KeyboardEvent) => {
    if (e.key !== 'Escape') return
    e.preventDefault()
    e.stopPropagation()
    setOpen(false)
    trigger.current?.focus()
  }
  const grid = <YearOfMonths value={value} min={min} max={max} onPick={pick} />

  return (
    <div className="-ml-2 flex items-center md:ml-0 md:gap-1">
      <MonthButton label="Previous month" disabled={value <= min} onClick={() => step(-1)}>
        ‹
      </MonthButton>
      <span className="relative flex flex-col">
        <button
          ref={trigger}
          type="button"
          aria-haspopup="dialog"
          aria-expanded={open}
          onClick={() => setOpen(!open)}
          className="flex h-touch w-38 cursor-pointer items-center justify-center gap-1 rounded-md text-heading font-semibold whitespace-nowrap hover:bg-surface-hover md:h-9 md:w-44 md:border md:border-border-control md:bg-surface"
        >
          {monthLabel(`${value}-01`)}
          <Icon name="chevronDown" size={16} />
        </button>
        {desktop && open && (
          <Popover role="dialog" label="Choose month" align="start" width="w-72 p-3" onClose={close} onKeyDown={escape}>
            {grid}
          </Popover>
        )}
      </span>
      <MonthButton label="Next month" disabled={value >= max} onClick={() => step(1)}>
        ›
      </MonthButton>
      {!desktop && (
        <Dialog open={open} onClose={close} title="Month">
          {grid}
        </Dialog>
      )}
    </div>
  )
}

function YearOfMonths({ value, min, max, onPick }: Omit<MonthPickerProps, 'onChange'> & { onPick: (month: string) => void }) {
  const [year, setYear] = useState(Number(value.slice(0, 4)))
  const months = Array.from({ length: 12 }, (_, i) => `${year}-${String(i + 1).padStart(2, '0')}`)

  return (
    <div className="flex flex-col gap-2">
      <div className="flex items-center justify-between">
        <MonthButton label="Previous year" disabled={`${year}` <= min.slice(0, 4)} onClick={() => setYear(year - 1)}>
          ‹
        </MonthButton>
        <span aria-live="polite" className="text-body font-semibold">
          {year}
        </span>
        <MonthButton label="Next year" disabled={`${year}` >= max.slice(0, 4)} onClick={() => setYear(year + 1)}>
          ›
        </MonthButton>
      </div>
      <div className="grid grid-cols-4 gap-1.5">
        {months.map((month) => (
          <button
            key={month}
            type="button"
            aria-label={monthLabel(`${month}-01`)}
            aria-pressed={month === value}
            disabled={month < min || month > max}
            onClick={() => onPick(month)}
            className={
              'h-touch cursor-pointer rounded-md text-body disabled:cursor-not-allowed disabled:text-text-faint md:h-9 md:text-label ' +
              (month === value ? 'bg-accent font-semibold text-on-accent' : 'enabled:bg-surface-subtle enabled:hover:bg-accent-tint')
            }
          >
            {monthName(`${month}-01`)}
          </button>
        ))}
      </div>
      <Button variant="quiet" onClick={() => onPick(max)} className="self-start">
        This month
      </Button>
    </div>
  )
}
