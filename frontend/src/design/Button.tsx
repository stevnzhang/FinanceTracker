import type { ButtonHTMLAttributes } from 'react'

type ButtonProps = ButtonHTMLAttributes<HTMLButtonElement> & {
  /** primary: the one main action on a screen */
  variant?: 'primary' | 'secondary' | 'quiet'
}

// Phone: 44px tall, 12px radius; desktop: 36px, 8px radius
const BASE =
  'inline-flex h-touch items-center justify-center gap-2 rounded-lg px-4 text-body font-semibold ' +
  'transition-colors cursor-pointer disabled:cursor-not-allowed md:h-9 md:rounded-md md:px-3.5'

const VARIANTS = {
  primary: 'bg-accent text-on-accent hover:bg-accent-strong disabled:bg-accent-soft',
  secondary:
    'border border-border-control bg-surface text-text hover:bg-surface-hover disabled:text-text-faint',
  quiet: 'text-accent hover:text-accent-strong hover:bg-accent-tint disabled:text-text-faint',
} as const

export function Button({ variant = 'primary', className, type = 'button', ...props }: ButtonProps) {
  return <button type={type} className={`${BASE} ${VARIANTS[variant]} ${className ?? ''}`} {...props} />
}
