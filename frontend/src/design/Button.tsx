import type { ButtonHTMLAttributes } from 'react'

type ButtonProps = ButtonHTMLAttributes<HTMLButtonElement> & {
  /** primary: the one main action on a screen; warning: archive, sign out; danger: deletes; attention: a choice still missing, such as Choose category */
  variant?: 'primary' | 'secondary' | 'quiet' | 'warning' | 'danger' | 'attention'
  /** small: an action inside a row, such as Archive; large: the full-width main action at the bottom of a phone sheet or the sign-in card */
  size?: 'default' | 'small' | 'large'
}

const BASE =
  'inline-flex items-center justify-center gap-2 font-semibold ' +
  'transition-colors cursor-pointer disabled:cursor-not-allowed'

// Default: 44px on phone, 36px on desktop; small: 36px on phone (still a 44px tap area), 32px on desktop; large: 56px on phone, 44px on desktop, full width
const SIZES = {
  default: 'h-touch rounded-lg px-4 text-body md:h-9 md:rounded-md md:px-3.5',
  small: 'relative h-9 rounded-md px-3 text-label before:absolute before:inset-x-0 before:-inset-y-1 md:h-8 md:px-2.5',
  large: 'h-14 w-full rounded-lg px-4 text-heading md:h-11 md:rounded-md md:text-body',
} as const

const VARIANTS = {
  primary: 'bg-accent text-on-accent hover:bg-accent-strong disabled:bg-accent-soft',
  secondary:
    'border border-border-control bg-surface text-text hover:bg-surface-hover disabled:text-text-faint',
  quiet: 'text-accent hover:text-accent-strong hover:bg-accent-tint disabled:text-text-faint',
  warning: 'border border-border-control bg-surface text-warning hover:bg-surface-hover disabled:text-text-faint',
  danger: 'border border-border-control bg-surface text-danger hover:bg-danger-tint disabled:text-text-faint',
  attention: 'border border-dashed border-warning/40 bg-warning-tint text-warning hover:border-warning disabled:text-text-faint',
} as const

export function Button({ variant = 'primary', size = 'default', className, type = 'button', ...props }: ButtonProps) {
  return <button type={type} className={`${BASE} ${SIZES[size]} ${VARIANTS[variant]} ${className ?? ''}`} {...props} />
}
