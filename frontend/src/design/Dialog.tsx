import { useEffect, useId, useRef, useState, type PointerEvent, type ReactNode } from 'react'
import { ToastHost } from './Toast'
import { useIsDesktop } from './useIsDesktop'

type DialogProps = {
  open: boolean
  /** Called on ×, Esc, a tap outside or dragging the sheet down */
  onClose: () => void
  title: string
  /** Phone: the sheet always takes its full height, so shorter content never moves its top */
  fullHeight?: boolean
  /** A small action beside ×, such as Clear on a filter sheet */
  action?: ReactNode
  /** Desktop: the dialog is 760px wide instead of 480px */
  wide?: boolean
  /** Pinned below the scrolling content, such as Back and Continue */
  footer?: ReactNode
  children: ReactNode
}

// How far a sheet is dragged down before letting go closes it
const CLOSE_AFTER_PX = 96

/** A centred dialog on desktop and a bottom sheet on phones; the header stays put while the content scrolls */
export function Dialog({ open, onClose, title, fullHeight = false, action, wide = false, footer, children }: DialogProps) {
  const ref = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const desktop = useIsDesktop()
  const [scrolled, setScrolled] = useState(false)
  const drag = useRef<{ startY: number; moved: number } | null>(null)
  const pressedOutside = useRef(false)

  useEffect(() => {
    const dialog = ref.current
    if (open && !dialog?.open) {
      dialog?.style.removeProperty('transform')
      dialog?.showModal()
      // autoFocus runs while the dialog is still hidden, so the field to start in is marked data-autofocus; without one the dialog itself takes the focus, never ×
      const start = dialog?.querySelector<HTMLElement>('[data-autofocus]') ?? dialog
      start?.focus()
    }
    if (!open && dialog?.open) dialog.close()
  }, [open])

  // Phone: the sheet follows a finger on its header, and closes if pulled far enough
  const slide = (y: number, animate: boolean) => {
    const dialog = ref.current
    if (!dialog) return
    dialog.style.transition = animate ? 'transform var(--duration-base)' : 'none'
    dialog.style.transform = y > 0 ? `translateY(${y}px)` : ''
  }
  const dragStart = (e: PointerEvent<HTMLDivElement>) => {
    if (desktop || (e.target as HTMLElement).closest('button')) return
    e.currentTarget.setPointerCapture(e.pointerId)
    drag.current = { startY: e.clientY, moved: 0 }
  }
  const dragMove = (e: PointerEvent<HTMLDivElement>) => {
    if (!drag.current) return
    drag.current.moved = Math.max(0, e.clientY - drag.current.startY)
    slide(drag.current.moved, false)
  }
  const dragEnd = () => {
    if (!drag.current) return
    const { moved } = drag.current
    drag.current = null
    if (moved < CLOSE_AFTER_PX) return slide(0, true)
    slide(ref.current?.offsetHeight ?? moved, true)
    setTimeout(onClose, 200)
  }

  return (
    <dialog
      ref={ref}
      aria-labelledby={titleId}
      tabIndex={-1}
      // React passes a nested dialog's close up the tree, so only this dialog's own close counts
      onClose={(e) => e.target === e.currentTarget && onClose()}
      // Not every browser closes a dialog on Esc by itself; an open list inside keeps the key to itself
      onKeyDown={(e) => {
        if (e.key !== 'Escape' || e.nativeEvent.isComposing) return
        e.preventDefault()
        e.stopPropagation()
        onClose()
      }}
      // A click on the backdrop closes only if the press started there too, so dragging a text selection past the edge doesn't
      onPointerDown={(e) => (pressedOutside.current = e.target === e.currentTarget)}
      onClick={(e) => e.target === e.currentTarget && pressedOutside.current && onClose()}
      className={
        'mx-0 mt-auto mb-0 w-full max-w-none flex-col overflow-hidden rounded-t-sheet bg-surface text-text shadow-dialog outline-none backdrop:bg-overlay open:flex ' +
        'md:mx-auto md:mt-24 md:h-fit md:max-h-dialog-max md:rounded-xl ' +
        (wide ? 'md:w-dialog-wide ' : 'md:w-dialog ') +
        (fullHeight ? 'h-full' : '')
      }
    >
      <div
        onPointerDown={dragStart}
        onPointerMove={dragMove}
        onPointerUp={dragEnd}
        onPointerCancel={dragEnd}
        className={
          'flex shrink-0 touch-none flex-col gap-4 border-b px-5 pt-2.5 pb-3 md:touch-auto md:px-6 md:pt-6 md:pb-4 ' +
          (scrolled ? 'border-divider' : 'border-transparent')
        }
      >
        <div aria-hidden="true" className="h-1.5 w-10 self-center rounded-full bg-border-control md:hidden" />
        <div className="flex items-center justify-between">
          <h2 id={titleId} className="text-heading font-semibold">
            {title}
          </h2>
          <span className="flex items-center gap-2">
            {action}
            <button
              type="button"
              aria-label="Close"
              onClick={onClose}
              className="flex size-touch cursor-pointer items-center justify-center rounded-full bg-surface-subtle text-title text-text-secondary md:size-9 md:rounded-md"
            >
              ×
            </button>
          </span>
        </div>
      </div>
      <div
        onScroll={(e) => setScrolled(e.currentTarget.scrollTop > 0)}
        // Sized by its content and shrunk to fit (Safari collapses a zero-basis flex child here); it scrolls up and down only
        className="flex min-h-0 flex-auto flex-col overflow-x-hidden overflow-y-auto overscroll-contain px-5 pt-1 pb-6 md:px-6 md:pb-6"
      >
        {open && children}
      </div>
      {open && footer && (
        <div className="flex shrink-0 justify-end gap-2 border-t border-divider bg-surface px-5 py-3 md:px-6 md:py-3.5">{footer}</div>
      )}
      {open && <ToastHost />}
    </dialog>
  )
}
