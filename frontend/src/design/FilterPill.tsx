import type { ButtonHTMLAttributes } from 'react'

type FilterPillProps = ButtonHTMLAttributes<HTMLButtonElement> & {
  /** Green while it narrows or reorders the list, or while it is the chosen option */
  on?: boolean
}

/** Phone list filter: a 40px pill (44px tap area) that opens a sheet or is one choice inside it */
export function FilterPill({ on = false, className, type = 'button', ...props }: FilterPillProps) {
  return (
    <button
      type={type}
      className={
        'relative flex h-10 shrink-0 cursor-pointer items-center gap-1.5 rounded-full border px-3.5 text-body whitespace-nowrap before:absolute before:inset-x-0 before:-inset-y-0.5 ' +
        (on ? 'border-accent bg-accent-tint font-semibold text-accent-strong' : 'border-border-control bg-surface text-text') +
        ` ${className ?? ''}`
      }
      {...props}
    />
  )
}
