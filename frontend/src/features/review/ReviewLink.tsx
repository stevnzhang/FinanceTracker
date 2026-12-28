import { Link } from 'react-router'
import { Icon } from '../../design/Icon'

type ReviewLinkProps = { noteworthy: number; unreviewed: number; desktop?: boolean }

/** Top of Home: on the phone opens the noteworthy charges or, when there are none, everything unreviewed; on desktop the Transactions list filtered to them */
export function ReviewLink({ noteworthy, unreviewed, desktop = false }: ReviewLinkProps) {
  if (unreviewed === 0) return null
  return (
    <Link
      to={desktop ? '/transactions?review=unreviewed' : noteworthy > 0 ? '/review' : '/review?all=1'}
      className="flex min-h-14 items-center gap-3 rounded-xl border border-border bg-surface px-4.5 py-3 text-text no-underline active:bg-surface-subtle"
    >
      <span className="flex size-icon-list shrink-0 items-center justify-center rounded-full bg-accent-tint text-accent">
        <Icon name="check" size={18} />
      </span>
      <span className="flex flex-1 flex-col">
        <span className="text-body font-semibold">Review transactions</span>
        <span className="text-label text-text-muted">{noteworthy > 0 && !desktop ? `${noteworthy} noteworthy` : `${unreviewed} unreviewed`}</span>
      </span>
      <span aria-hidden="true" className="text-title text-chevron">
        ›
      </span>
    </Link>
  )
}
