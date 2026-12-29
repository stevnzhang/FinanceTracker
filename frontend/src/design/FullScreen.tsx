import { useEffect, useId, useRef, type ReactNode } from 'react'
import { Button } from './Button'

type FullScreenProps = {
  open: boolean
  title: string
  /** Called on Cancel and Esc */
  onCancel: () => void
  /** What leaving is called: Back where there is nothing to lose */
  cancelLabel?: 'Cancel' | 'Back'
  /** The action on the right of the header, such as Save */
  action?: ReactNode
  /** Over the dialog's content, such as where its toasts go */
  footer?: ReactNode
  children: ReactNode
}

/** Phone: a screen over the whole page, or on desktop a panel along the right edge like Drawer, such as editing a transaction; Cancel on the left, its action on the right, and only the body scrolls; toasts wait for the page, so none covers Save */
export function FullScreen({ open, title, onCancel, cancelLabel = 'Cancel', action, footer, children }: FullScreenProps) {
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
      // React passes a nested dialog's close up the tree, so only this dialog's own close counts; one that is open again got the event of its last closing late
      onClose={(e) => e.target === e.currentTarget && !e.currentTarget.open && onCancel()}
      className="m-0 h-dvh max-h-none w-full max-w-none flex-col bg-surface text-text outline-none open:flex md:ml-auto md:w-drawer md:shadow-dialog md:backdrop:bg-overlay"
    >
      <header className="flex h-header shrink-0 items-center gap-2 border-b border-border px-1">
        <span className="flex flex-1">
          <Button variant="quiet" onClick={onCancel}>
            {cancelLabel}
          </Button>
        </span>
        <h2 id={titleId} className="text-body font-semibold">
          {title}
        </h2>
        <span className="flex flex-1 justify-end">{action}</span>
      </header>
      <div className="flex min-h-0 flex-auto flex-col overflow-x-hidden overflow-y-auto overscroll-contain px-4 pt-4 pb-8">{open && children}</div>
      {open && footer}
    </dialog>
  )
}
