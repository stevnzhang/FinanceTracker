import type { InputHTMLAttributes, ReactNode } from 'react'

const CONTROL =
  'h-13 w-full rounded-lg border border-border-control bg-surface px-4 text-field text-text outline-none ' +
  'focus:border-2 focus:border-accent aria-invalid:border-2 aria-invalid:border-warning ' +
  'disabled:bg-surface-subtle disabled:text-text-muted md:h-11 md:rounded-md md:px-3.5'

/** A one-line text box; phone 52px, desktop 44px; aria-invalid gives it the error border */
export function Input({ className, ...props }: InputHTMLAttributes<HTMLInputElement>) {
  return <input className={`${CONTROL} ${className ?? ''}`} {...props} />
}

type FieldProps = {
  label: string
  /** Shown on the right of the label, such as "Filled from Uber" */
  hint?: ReactNode
  /** A broken rule from the server, shown under the control */
  error?: string
  children: ReactNode
}

/** A labelled control; the label wraps it so a tap on the label focuses it */
export function Field({ label, hint, error, children }: FieldProps) {
  return (
    <label className="flex flex-col gap-1.5 text-label text-text-muted">
      <span className="flex justify-between gap-2 font-medium">
        {label}
        {hint && <span className="text-caption font-normal text-accent">{hint}</span>}
      </span>
      {children}
      {error && <span className="text-caption text-warning">{error}</span>}
    </label>
  )
}
