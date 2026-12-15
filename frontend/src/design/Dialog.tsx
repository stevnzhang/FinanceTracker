import { useEffect, useId, useRef, type ReactNode } from 'react'
import { ToastHost } from './Toast'

type DialogProps = {
  open: boolean
  /** Called on ×, Esc or a tap outside */
  onClose: () => void
  title: string
  children: ReactNode
}

/** A centred dialog on desktop and a bottom sheet on phones, on the browser's own modal dialog */
export function Dialog({ open, onClose, title, children }: DialogProps) {
  const ref = useRef<HTMLDialogElement>(null)
  const titleId = useId()

  useEffect(() => {
    const dialog = ref.current
    if (open && !dialog?.open) dialog?.showModal()
    if (!open && dialog?.open) dialog.close()
  }, [open])

  return (
    <dialog
      ref={ref}
      aria-labelledby={titleId}
      onClose={onClose}
      // A click on the dialog element itself is a click on the backdrop
      onClick={(e) => e.target === e.currentTarget && onClose()}
      className={
        'mx-0 mt-auto mb-0 w-full max-w-none rounded-t-sheet bg-surface text-text shadow-dialog backdrop:bg-overlay ' +
        'md:mx-auto md:mt-24 md:w-dialog md:rounded-xl'
      }
    >
      <div className="flex flex-col gap-4 px-5 pt-2.5 pb-6 md:p-6">
        <div aria-hidden="true" className="h-1.5 w-10 self-center rounded-full bg-border-control md:hidden" />
        <div className="flex items-center justify-between">
          <h2 id={titleId} className="text-heading font-semibold">
            {title}
          </h2>
          <button
            type="button"
            aria-label="Close"
            onClick={onClose}
            className="flex size-touch cursor-pointer items-center justify-center rounded-full bg-surface-subtle text-title text-text-secondary md:size-9 md:rounded-md"
          >
            ×
          </button>
        </div>
        {open && children}
      </div>
      {open && <ToastHost />}
    </dialog>
  )
}
