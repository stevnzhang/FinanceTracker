import type { ReactNode } from 'react'
import { Link } from 'react-router'

type FigureProps = {
  label: ReactNode
  /** The amount */
  children: ReactNode
  /** What opens the transactions behind it: a click on desktop, another screen on phones; without either it is plain text */
  onClick?: () => void
  to?: string
  /** row: the label left and the amount right; inline: side by side, sized by its content */
  layout?: 'row' | 'inline'
}

/** A labelled amount; one that opens something tints under the pointer, and on phones, which have none, ends in › */
export function Figure({ label, children, onClick, to, layout = 'row' }: FigureProps) {
  const opens = onClick || to
  const className =
    '-mx-2 rounded-md px-2 text-left text-body text-text no-underline ' +
    (layout === 'row' ? 'flex flex-col gap-0.5 py-1 md:flex-row md:items-center md:justify-between md:gap-3 md:py-1.5 ' : 'flex items-center gap-1.5 py-2 md:py-1.5 ') +
    (opens ? 'cursor-pointer hover:bg-surface-subtle active:bg-surface-subtle' : '')
  const content = (
    <>
      <span className={'text-text-muted ' + (layout === 'row' ? 'text-caption md:text-body' : 'text-label')}>{label}</span>
      <span className="flex items-center gap-1.5 font-semibold">
        {children}
        {opens && (
          <span aria-hidden="true" className="font-normal text-chevron md:hidden">
            ›
          </span>
        )}
      </span>
    </>
  )
  if (to)
    return (
      <Link to={to} className={className}>
        {content}
      </Link>
    )
  if (onClick)
    return (
      <button type="button" onClick={onClick} className={className}>
        {content}
      </button>
    )
  return <div className={className}>{content}</div>
}
