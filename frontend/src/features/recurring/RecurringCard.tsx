import { Link, useNavigate } from 'react-router'
import { LoadError } from '../../design/LoadError'
import { LIST_CARD } from '../../design/patterns'
import { Skeleton } from '../../design/Skeleton'
import { useToday } from '../ledger/useLedger'
import { dueLabel } from './dueLabel'
import { ItemRow } from './ItemRow'
import { useRecurring } from './useRecurring'

const SHOWN = 3

/** Home: the next few expected, and the way to the Recurring screen */
export function RecurringCard() {
  const today = useToday()
  const navigate = useNavigate()
  const recurring = useRecurring()
  const data = recurring.data
  const items = new Map(data?.items.map((i) => [i.key, i]))
  const next = data ? [...data.nextSevenDays.entries, ...data.later.entries].slice(0, SHOWN) : []

  return (
    <section className="flex flex-col gap-2 md:gap-3">
      <div className="flex items-baseline justify-between px-0.5">
        <h2 className="text-heading font-semibold">Recurring</h2>
        <Link to="/recurring" className="text-label font-medium text-accent no-underline">
          All recurring <span aria-hidden="true">›</span>
        </Link>
      </div>
      {recurring.isError && !data ? (
        <LoadError busy={recurring.isFetching} onRetry={() => void recurring.refetch()} />
      ) : !data ? (
        <Skeleton className="h-32 w-full rounded-lg" />
      ) : (
        <div className={LIST_CARD + ' divide-y divide-divider'}>
          {next.length === 0 && <p className="px-4 py-3 text-label text-text-muted">Nothing expected</p>}
          {next.map((e) => (
            <ItemRow key={e.key} item={items.get(e.key)!} detail={dueLabel(e.date, today)} onOpen={() => navigate('/recurring')} />
          ))}
        </div>
      )}
    </section>
  )
}
