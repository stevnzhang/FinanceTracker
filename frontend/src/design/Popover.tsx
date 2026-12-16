import { useEffect, useLayoutEffect, useRef, type KeyboardEvent, type ReactNode } from 'react'
import { MENU_PANEL } from './Menu'
import { useDismiss } from './useDismiss'

type PopoverProps = {
  /** listbox for a list of choices, dialog for anything else such as a calendar */
  role: 'listbox' | 'dialog'
  label: string
  /** Which edge of the trigger the panel lines up with */
  align: 'start' | 'end'
  /** Tailwind width class, such as w-65 */
  width: string
  onClose: () => void
  onKeyDown?: (e: KeyboardEvent<HTMLDivElement>) => void
  /** Extra attributes for the listbox, such as the active option */
  activeDescendant?: string
  /** Off when something inside takes the focus itself, such as a calendar's day */
  takeFocus?: boolean
  children: ReactNode
}

// Space kept between the trigger and the panel, and between the panel and the window's edge
const GAP = 6

/**
 * A desktop panel under its trigger, on the browser's top layer so a scrolling dialog can't cut it off;
 * it flips above the trigger when there's no room below; render it inside the trigger's wrapper
 */
export function Popover({ role, label, align, width, onClose, onKeyDown, activeDescendant, takeFocus = true, children }: PopoverProps) {
  const ref = useRef<HTMLDivElement>(null)
  useDismiss(ref, onClose)

  useLayoutEffect(() => {
    const panel = ref.current
    const anchor = panel?.parentElement
    if (!panel || !anchor) return
    panel.showPopover()
    const place = () => {
      const a = anchor.getBoundingClientRect()
      const below = a.bottom + GAP
      const top = below + panel.offsetHeight > window.innerHeight - GAP ? Math.max(GAP, a.top - GAP - panel.offsetHeight) : below
      const left = align === 'end' ? a.right - panel.offsetWidth : a.left
      panel.style.top = `${top}px`
      panel.style.left = `${Math.max(GAP, left)}px`
    }
    place()
    // Follows the trigger when a dialog or the page scrolls
    window.addEventListener('scroll', place, true)
    window.addEventListener('resize', place)
    return () => {
      window.removeEventListener('scroll', place, true)
      window.removeEventListener('resize', place)
    }
  }, [align])

  useEffect(() => {
    if (takeFocus) ref.current?.focus()
  }, [takeFocus])

  return (
    <div
      ref={ref}
      popover="manual"
      role={role}
      aria-label={label}
      aria-activedescendant={activeDescendant}
      tabIndex={-1}
      onKeyDown={onKeyDown}
      className={`${MENU_PANEL} fixed inset-auto m-0 text-text outline-none ${width}`}
    >
      {children}
    </div>
  )
}
