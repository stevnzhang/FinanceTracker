import { useCallback, useId, useState, type KeyboardEvent, type ReactNode } from 'react'
import { Dialog } from './Dialog'
import type { IconName } from './icons'
import { MenuOption } from './Menu'
import { Popover } from './Popover'
import { useIsDesktop } from './useIsDesktop'

export type PickerOption<T extends string> = { value: T; label: string; detail?: string; icon?: IconName }

type TriggerProps = { 'aria-haspopup': 'listbox'; 'aria-expanded': boolean; onClick: () => void }

type PickerProps<T extends string> = {
  /** The list's name, such as "Move from"; the phone sheet's title */
  title: string
  options: PickerOption<T>[]
  value: T | null
  onChange: (value: NoInfer<T>) => void
  /** Which edge of the trigger the desktop list lines up with */
  align?: 'start' | 'end'
  /** The button that opens the list; spread the given props onto it */
  children: (trigger: TriggerProps) => ReactNode
}

/** Our own dropdown: a list under the trigger on desktop, a bottom sheet on phones */
export function Picker<T extends string>({ title, options, value, onChange, align = 'start', children }: PickerProps<T>) {
  const desktop = useIsDesktop()
  const [open, setOpen] = useState(false)
  const close = useCallback(() => setOpen(false), [])
  const pick = (v: T) => {
    onChange(v)
    setOpen(false)
  }
  const trigger = children({ 'aria-haspopup': 'listbox', 'aria-expanded': open, onClick: () => setOpen(!open) })

  if (!desktop)
    return (
      <>
        {trigger}
        <Dialog open={open} onClose={close} title={title}>
          <div role="listbox" aria-label={title} className="flex flex-col">
            {options.map((o) => (
              <MenuOption key={o.value} {...o} selected={o.value === value} onSelect={() => pick(o.value)} />
            ))}
          </div>
        </Dialog>
      </>
    )

  return (
    <span className="relative flex flex-col">
      {trigger}
      {open && <DesktopList title={title} options={options} value={value} align={align} onPick={pick} onClose={close} />}
    </span>
  )
}

type DesktopListProps<T extends string> = {
  title: string
  options: PickerOption<T>[]
  value: T | null
  align: 'start' | 'end'
  onPick: (value: T) => void
  onClose: () => void
}

/** Takes focus while open: arrow keys move, Enter picks, Esc or a click outside closes */
function DesktopList<T extends string>({ title, options, value, align, onPick, onClose }: DesktopListProps<T>) {
  const listId = useId()
  const [active, setActive] = useState(() => Math.max(0, options.findIndex((o) => o.value === value)))

  const keys = (e: KeyboardEvent) => {
    const moves: Record<string, number> = { ArrowDown: 1, ArrowUp: -1 }
    if (e.key in moves) setActive((i) => (i + moves[e.key] + options.length) % options.length)
    else if (e.key === 'Enter' && options[active]) onPick(options[active].value)
    else if (e.key === 'Escape' || e.key === 'Tab') onClose()
    else return
    // Keeps Esc from also closing a dialog the list is in, and Enter from sending its form
    if (e.key !== 'Tab') e.preventDefault()
    e.stopPropagation()
  }

  return (
    <Popover
      role="listbox"
      label={title}
      align={align}
      width="w-65"
      onClose={onClose}
      onKeyDown={keys}
      activeDescendant={options[active] ? `${listId}-${active}` : undefined}
    >
      {options.map((o, i) => (
        <MenuOption
          key={o.value}
          id={`${listId}-${i}`}
          {...o}
          selected={o.value === value}
          active={i === active}
          onSelect={() => onPick(o.value)}
        />
      ))}
    </Popover>
  )
}
