import { useEffect, useRef } from 'react'
import { Button } from '../../design/Button'
import { Icon } from '../../design/Icon'
import { LoadError } from '../../design/LoadError'
import { Money } from '../../design/Money'
import { Skeleton, SkeletonRow } from '../../design/Skeleton'
import { type EditProblem } from './useTransactionEdits'
import { useTransactionTotals, type Filters } from './useTransactions'

/** A save that failed: the reason, Try again when the server couldn't be reached, and Dismiss */
export function ProblemLine({ problem, onDismiss }: { problem: EditProblem; onDismiss: () => void }) {
  return (
    <div role="alert" className="flex flex-wrap items-center gap-x-3 gap-y-1 text-label text-warning">
      <span>Not saved: {problem.message}</span>
      {problem.retry && (
        <Button variant="quiet" size="small" onClick={problem.retry}>
          <Icon name="retry" size={16} />
          Try again
        </Button>
      )}
      <Button variant="quiet" size="small" onClick={onDismiss}>
        Dismiss
      </Button>
    </div>
  )
}

/** "12 transactions · Spent $1,981.90 · Income $6,000.00", added up by the server */
export function Summary({ filters, className }: { filters: Filters; className: string }) {
  const totals = useTransactionTotals(filters)
  if (!totals.data) return totals.isError ? null : <Skeleton className="h-3.5 w-64" />
  const { count, spent, income } = totals.data
  return (
    <span className={`text-text-muted ${className}`}>
      {count} {count === 1 ? 'transaction' : 'transactions'} · Spent <Money amount={spent} /> · Income <Money amount={income} />
    </span>
  )
}

/** Loads the next page as the end of the list scrolls into view */
export function MoreRows({ loading, failed, onMore }: { loading: boolean; failed: boolean; onMore: () => void }) {
  const ref = useRef<HTMLDivElement>(null)
  const more = useRef(onMore)
  useEffect(() => {
    more.current = onMore
  })
  useEffect(() => {
    const el = ref.current
    if (!el || failed || loading) return
    const watch = new IntersectionObserver((entries) => entries[0]?.isIntersecting && more.current(), { rootMargin: '400px' })
    watch.observe(el)
    return () => watch.disconnect()
  }, [failed, loading])

  if (failed) return <LoadError className="px-3.5 py-4 md:px-5" onRetry={onMore} />
  return <div ref={ref}>{loading && <SkeletonRow />}</div>
}

export function ListSkeleton() {
  return (
    <div className="flex flex-col py-2">
      <Skeleton className="mx-3.5 my-2 h-3.5 w-28 md:mx-5" />
      <SkeletonRow />
      <SkeletonRow />
      <SkeletonRow />
      <Skeleton className="mx-3.5 my-2 h-3.5 w-28 md:mx-5" />
      <SkeletonRow />
      <SkeletonRow />
    </div>
  )
}
