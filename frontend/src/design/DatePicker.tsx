import { useCallback, useEffect, useRef, useState, type KeyboardEvent, type ReactNode } from 'react'
import { Button } from './Button'
import { addDays, addMonths, dayHeader, daysInMonth, monthLabel } from './dates'
import { Dialog } from './Dialog'
import { Popover } from './Popover'
import { useIsDesktop } from './useIsDesktop'

type TriggerProps = { 'aria-haspopup': 'dialog'; 'aria-expanded': boolean; onClick: () => void }

type DatePickerProps = {
  /** The calendar's name, such as "Date"; the phone sheet's title */
  title: string
  /** The chosen day, yyyy-mm-dd */
  value: string
  today: string
  /** The last day that can be picked, such as today for a starting balance */
  max?: string
  onChange: (day: string) => void
  /** Which edge of the trigger the desktop calendar lines up with */
  align?: 'start' | 'end'
  /** The button that opens the calendar; spread the given props onto it */
  children: (trigger: TriggerProps) => ReactNode
}

/** Our own date picker: a calendar under the trigger on desktop, a bottom sheet on phones */
export function DatePicker({ title, value, today, max, onChange, align = 'start', children }: DatePickerProps) {
  const desktop = useIsDesktop()
  const [open, setOpen] = useState(false)
  const close = useCallback(() => setOpen(false), [])
  const pick = (day: string) => {
    onChange(day)
    setOpen(false)
  }
  const trigger = children({ 'aria-haspopup': 'dialog', 'aria-expanded': open, onClick: () => setOpen(!open) })
  const calendar = <Calendar value={value} today={today} max={max} onPick={pick} onEscape={desktop ? close : undefined} />

  if (!desktop)
    return (
      <>
        {trigger}
        <Dialog open={open} onClose={close} title={title}>
          {calendar}
        </Dialog>
      </>
    )

  return (
    <span className="relative flex flex-col">
      {trigger}
      {open && (
        <Popover role="dialog" label={title} align={align} width="w-76 p-3" onClose={close} takeFocus={false}>
          {calendar}
        </Popover>
      )}
    </span>
  )
}

type CalendarProps = { value: string; today: string; max?: string; onPick: (day: string) => void; onEscape?: () => void }

const WEEKDAYS = ['S', 'M', 'T', 'W', 'T', 'F', 'S']

/** One month at a time; arrow keys move a day or a week, Page Up and Down a month, Enter picks */
function Calendar({ value, today, max, onPick, onEscape }: CalendarProps) {
  const [active, setActive] = useState(value)
  const grid = useRef<HTMLDivElement>(null)
  const month = active.slice(0, 7)
  const lead = new Date(`${month}-01T00:00:00Z`).getUTCDay()
  const days = Array.from({ length: daysInMonth(month) }, (_, i) => `${month}-${String(i + 1).padStart(2, '0')}`)
  const allowed = (day: string) => !max || day <= max

  // The active day holds the focus once the keyboard is in the calendar
  useEffect(() => {
    if (onEscape || grid.current?.contains(document.activeElement))
      grid.current?.querySelector<HTMLButtonElement>('[tabindex="0"]')?.focus()
  }, [active, onEscape])

  const keys = (e: KeyboardEvent) => {
    const moves: Record<string, number> = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -7, ArrowDown: 7 }
    if (e.key in moves) setActive(addDays(active, moves[e.key]))
    else if (e.key === 'PageUp' || e.key === 'PageDown') setActive(addMonths(active, e.key === 'PageUp' ? -1 : 1))
    else if (e.key === 'Enter' && allowed(active)) onPick(active)
    else return
    // Keeps Esc from also closing a dialog the calendar is in, and Enter from sending its form
    e.preventDefault()
    e.stopPropagation()
  }

  // Esc closes the desktop calendar from anywhere in it, without also closing a dialog it is in
  const escape = (e: KeyboardEvent) => {
    if (e.key !== 'Escape' || !onEscape) return
    e.preventDefault()
    e.stopPropagation()
    onEscape()
  }

  return (
    <div onKeyDown={escape} className="flex flex-col gap-2">
      <div className="flex items-center justify-between">
        <MonthButton label="Previous month" onClick={() => setActive(addMonths(active, -1))}>
          ‹
        </MonthButton>
        <span aria-live="polite" className="text-body font-semibold">
          {monthLabel(active)}
        </span>
        <MonthButton label="Next month" onClick={() => setActive(addMonths(active, 1))}>
          ›
        </MonthButton>
      </div>
      <div ref={grid} role="group" aria-label={monthLabel(active)} onKeyDown={keys} className="grid grid-cols-7 justify-items-center gap-1">
        {WEEKDAYS.map((d, i) => (
          <span key={i} aria-hidden="true" className="text-micro text-text-muted">
            {d}
          </span>
        ))}
        {Array.from({ length: lead }, (_, i) => (
          <span key={`lead-${i}`} />
        ))}
        {days.map((day) => {
          const chosen = day === value
          return (
            <button
              key={day}
              type="button"
              tabIndex={day === active ? 0 : -1}
              aria-pressed={chosen}
              aria-label={dayHeader(day, today) + (day === today ? ', today' : '')}
              disabled={!allowed(day)}
              onClick={() => onPick(day)}
              className={
                'flex size-touch cursor-pointer items-center justify-center rounded-full text-body md:size-9 md:text-label ' +
                'disabled:cursor-not-allowed disabled:text-text-faint ' +
                (chosen
                  ? 'bg-accent font-semibold text-on-accent'
                  : day === today
                    ? 'border border-accent font-semibold text-accent-strong hover:bg-accent-tint'
                    : 'text-text hover:bg-surface-hover')
              }
            >
              {Number(day.slice(8))}
            </button>
          )
        })}
      </div>
      <Button variant="quiet" onClick={() => allowed(today) && onPick(today)} className="self-start">
        Today
      </Button>
    </div>
  )
}

type MonthButtonProps = { label: string; disabled?: boolean; onClick: () => void; children: ReactNode }

/** A round ‹ or › that moves by a month or a year */
export function MonthButton({ label, disabled, onClick, children }: MonthButtonProps) {
  return (
    <button
      type="button"
      aria-label={label}
      onClick={onClick}
      disabled={disabled}
      className="flex size-touch cursor-pointer items-center justify-center rounded-full text-title text-text-secondary hover:bg-surface-hover disabled:invisible md:size-9"
    >
      {children}
    </button>
  )
}
