import { useEffect, useId, useRef, type ReactNode } from 'react'
import { CloseButton } from './CloseButton'

type DrawerProps = {
  open: boolean
  /** Called on ×, Esc and a click outside */
  onClose: () => void
  title: string
  /** A quiet line over the title, such as the month */
  subtitle: string
  /** Pinned below the scrolling content, such as a link to the whole list */
  footer?: ReactNode
  children: ReactNode
}

/** Desktop: a panel along the right edge, over the page, for what is behind a figure; only its body scrolls */
export function Drawer({ open, onClose, title, subtitle, footer, children }: DrawerProps) {
  const ref = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const pressedOutside = useRef(false)

  useEffect(() => {
    const dialog = ref.current
    if (open && dialog && !dialog.open) {
      dialog.showModal()
      dialog.focus()
    }
    if (!open && dialog?.open) dialog.close()
  }, [open])

  return (
    <dialog
      ref={ref}
      aria-labelledby={titleId}
      tabIndex={-1}
      // One that is open again got the event of its last closing late
      onClose={(e) => e.target === e.currentTarget && !e.currentTarget.open && onClose()}
      onKeyDown={(e) => {
        // Esc in a screen opened over this one closes only that screen
        if (e.key !== 'Escape' || (e.target as Element).closest('dialog') !== e.currentTarget) return
        e.preventDefault()
        e.stopPropagation()
        onClose()
      }}
      // A click outside closes only if the press started there too
      onPointerDown={(e) => (pressedOutside.current = e.target === e.currentTarget)}
      onClick={(e) => e.target === e.currentTarget && pressedOutside.current && onClose()}
      className="mt-0 mr-0 mb-0 ml-auto h-dvh max-h-none w-drawer max-w-full flex-col bg-surface text-text shadow-dialog outline-none backdrop:bg-overlay open:flex"
    >
      {open && (
        <>
          <div className="flex shrink-0 items-start justify-between gap-3 px-6 pt-6 pb-4">
            <div className="flex min-w-0 flex-col gap-1">
              <span className="text-label text-text-muted">{subtitle}</span>
              <h2 id={titleId} className="text-title font-semibold">
                {title}
              </h2>
            </div>
            <CloseButton onClick={onClose} />
          </div>
          <div className="flex min-h-0 flex-auto flex-col gap-4 overflow-x-hidden overflow-y-auto overscroll-contain px-6 pb-6">{children}</div>
          {footer && <div className="flex shrink-0 flex-col border-t border-divider px-6 py-3.5">{footer}</div>}
        </>
      )}
    </dialog>
  )
}
