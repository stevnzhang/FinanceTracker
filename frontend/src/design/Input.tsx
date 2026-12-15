import type { InputHTMLAttributes, ReactNode, SelectHTMLAttributes } from 'react'

const CONTROL =
  'h-13 w-full rounded-lg border border-border-control bg-surface px-4 text-body text-text outline-none ' +
  'focus:border-2 focus:border-accent disabled:bg-surface-subtle disabled:text-text-muted md:h-11 md:rounded-md md:px-3.5'

/** A one-line text box; phone 52px, desktop 44px */
export function Input({ className, ...props }: InputHTMLAttributes<HTMLInputElement>) {
  return <input className={`${CONTROL} ${className ?? ''}`} {...props} />
}

/** The browser's own select, so phones show their native picker */
export function Select({ className, children, ...props }: SelectHTMLAttributes<HTMLSelectElement>) {
  return (
    <span className="relative flex">
      <select className={`${CONTROL} cursor-pointer appearance-none pr-9 ${className ?? ''}`} {...props}>
        {children}
      </select>
      <span aria-hidden="true" className="pointer-events-none absolute top-1/2 right-3.5 -translate-y-1/2 text-text-muted">
        ▾
      </span>
    </span>
  )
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
      <span className="flex justify-between gap-2">
        {label}
        {hint && <span className="text-caption text-accent">{hint}</span>}
      </span>
      {children}
      {error && <span className="text-caption text-danger">{error}</span>}
    </label>
  )
}
