import { monthLabel, monthName } from '../../design/dates'
import { Money } from '../../design/Money'
import { Skeleton } from '../../design/Skeleton'
import { useBudgetDetail, type Part } from './useBudget'

/** What the full months before this one came to, with their average as a dashed line, to help choose an amount */
export function SpendingHistory({ of, today }: { of: Part; today: string }) {
  const current = today.slice(0, 7)
  const { data } = useBudgetDetail(of, current, today)
  if (!data) return <Skeleton className="h-36 w-full" />
  const months = data.months.filter((m) => m.month < `${current}-01`)
  const shown = data.usualMonths > 0 ? months.slice(-data.usualMonths) : []
  if (data.usual === null || shown.length === 0) return <p className="text-label text-text-muted">No full month to show yet</p>
  const top = Math.max(data.usual, ...shown.map((m) => m.amount))
  const height = (amount: number) => `${top > 0 ? (Math.max(0, amount) / top) * 100 : 0}%`

  return (
    <div className="flex flex-col gap-3">
      <p className="text-label font-medium">
        Here's your {of.part === 'Income' ? 'income' : 'spending'} over the past {shown.length === 1 ? 'month' : `${shown.length} months`}.
      </p>
      <div className="relative pt-5">
        <ol className="flex gap-1.5">
          {shown.map(({ month, amount }) => (
            <li key={month} className="flex min-w-0 flex-1 flex-col items-center gap-1">
              <span className="sr-only">{monthLabel(month)}</span>
              <span className="flex h-20 w-full items-end">
                <span className="relative w-full rounded-t-sm bg-accent-soft" style={{ height: height(amount) }}>
                  <Money amount={amount} className="absolute bottom-full left-1/2 z-10 mb-0.5 -translate-x-1/2 bg-surface px-0.5 text-micro text-text-muted" />
                </span>
              </span>
              <span aria-hidden="true" className="text-caption text-text-muted">
                {monthName(month)}
              </span>
            </li>
          ))}
        </ol>
        <span aria-hidden="true" className="pointer-events-none absolute inset-x-0 top-5 h-20">
          <span className="absolute inset-x-0 border-t border-dashed border-accent" style={{ bottom: height(data.usual) }} />
        </span>
      </div>
      <p className="flex items-center gap-2 text-label text-text-muted">
        <span aria-hidden="true" className="w-5 border-t border-dashed border-accent" />
        <span>
          <Money amount={data.usual} className="font-semibold text-text" /> average
        </span>
      </p>
    </div>
  )
}
