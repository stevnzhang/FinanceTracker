import type { InputHTMLAttributes, ReactNode } from 'react'
import { Icon } from './Icon'

const CONTROL =
  'h-13 w-full rounded-lg border bg-surface px-4 text-field text-text outline-none ' +
  'focus:border-2 focus:border-accent aria-invalid:border-2 aria-invalid:border-warning ' +
  'disabled:bg-surface-subtle disabled:text-text-muted md:h-11 md:rounded-md md:px-3.5'

type InputProps = InputHTMLAttributes<HTMLInputElement> & {
  /** No border until hovered or focused, for a box inside a card of rows */
  quiet?: boolean
}

/** A one-line text box; phone 52px, desktop 44px; aria-invalid gives it the error border */
export function Input({ quiet = false, className, ...props }: InputProps) {
  const border = quiet ? 'border-transparent hover:border-border-control' : 'border-border-control'
  return <input className={`${CONTROL} ${border} ${className ?? ''}`} {...props} />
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

/** The list search box: a search icon inside an Input; Esc clears it, as browsers do, and leaves it */
export function SearchField({ className, ...props }: InputHTMLAttributes<HTMLInputElement>) {
  return (
    <span className={`relative flex ${className ?? ''}`}>
      <Icon name="search" size={16} className="pointer-events-none absolute top-1/2 left-3.5 -translate-y-1/2 text-text-muted" />
      <Input type="search" className="pl-10 md:pl-9.5" onKeyDown={(e) => e.key === 'Escape' && e.currentTarget.blur()} {...props} />
    </span>
  )
}
