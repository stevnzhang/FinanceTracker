import { useEffect, useId, useRef, type ReactNode } from 'react'
import { Button } from './Button'

type FullScreenProps = {
  open: boolean
  title: string
  /** Called on Cancel and Esc */
  onCancel: () => void
  /** The action on the right of the header, such as Save */
  action: ReactNode
  children: ReactNode
}

/** Phone: a screen over the whole page, such as editing a transaction, and a window in the middle on desktop; Cancel on the left, its action on the right, and only the body scrolls; toasts wait for the page, so none covers Save */
export function FullScreen({ open, title, onCancel, action, children }: FullScreenProps) {
  const ref = useRef<HTMLDialogElement>(null)
  const titleId = useId()

  useEffect(() => {
    const dialog = ref.current
    if (open && dialog && !dialog.open) {
      // The screen itself takes the focus, so no field is picked for you and the phone's keyboard stays down
      dialog.setAttribute('autofocus', '')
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
      // React passes a nested dialog's close up the tree, so only this dialog's own close counts
      onClose={(e) => e.target === e.currentTarget && onCancel()}
      className="m-0 h-dvh max-h-none w-full max-w-none flex-col bg-surface text-text outline-none open:flex md:m-auto md:h-auto md:max-h-[85dvh] md:w-120 md:rounded-lg md:shadow-popover"
    >
      <header className="flex h-header shrink-0 items-center gap-2 border-b border-border px-1">
        <span className="flex flex-1">
          <Button variant="quiet" onClick={onCancel}>
            Cancel
          </Button>
        </span>
        <h2 id={titleId} className="text-body font-semibold">
          {title}
        </h2>
        <span className="flex flex-1 justify-end">{action}</span>
      </header>
      <div className="flex min-h-0 flex-auto flex-col overflow-x-hidden overflow-y-auto overscroll-contain px-4 pt-4 pb-8">{open && children}</div>
    </dialog>
  )
}
