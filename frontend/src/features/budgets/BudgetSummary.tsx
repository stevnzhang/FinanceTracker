import { daysInMonth } from '../../design/dates'
import { Money } from '../../design/Money'
import { moneyText } from '../../design/moneyText'
import { LIST_CARD } from '../../design/patterns'
import { Ring } from '../../design/Ring'

type BudgetSummaryProps = {
  /** What the first line is called */
  label: string
  budgeted: number | null
  spent: number
  left: number | null
  /** Only on the current month */
  perDay: number | null
  today: string
}

/** What is spent as a ring around what is left, what that is per day, and the budget less what is spent */
export function BudgetSummary({ label, budgeted, spent, left, perDay, today }: BudgetSummaryProps) {
  const over = left !== null && left < 0
  return (
    <section aria-label={label} className={LIST_CARD + ' flex flex-col gap-4 p-4.5 md:p-6'}>
      {left === null || budgeted === null ? (
        <p className="text-body text-text-muted">Set Everything Else to see what is left to spend</p>
      ) : (
        <>
          <Ring share={budgeted > 0 ? spent / budgeted : 0} over={over}>
            <span className="text-label text-text-muted">{over ? 'Over budget' : 'Left to spend'}</span>
            <Money amount={Math.abs(left)} className={(moneyText(Math.abs(left)).length > 9 ? 'text-title' : 'text-figure') + ' leading-tight font-bold ' + (over ? 'text-danger' : '')} />
            <span className="text-label text-text-muted">
              of <Money amount={budgeted} />
            </span>
          </Ring>
          {!over && perDay !== null && <PerDay amount={perDay} today={today} className="text-center text-body text-balance" />}
        </>
      )}
      <dl className="flex flex-col divide-y divide-divider border-t border-divider">
        <Line sign="+" label={label} amount={budgeted} />
        <Line sign="−" label="Current spend" amount={spent} />
        <Line sign="=" label="Remaining" amount={left} />
      </dl>
    </section>
  )
}

/** "That's $30.00/day for the next 10 days of the month.", or short "That's $30.00/day for 10 days." */
export function PerDay({ amount, today, short = false, className }: { amount: number; today: string; short?: boolean; className?: string }) {
  const days = daysInMonth(today.slice(0, 7)) - Number(today.slice(8)) + 1
  return (
    <p className={className}>
      That's{' '}
      <span className="font-semibold">
        <Money amount={amount} />
        {days > 1 && '/day'}
      </span>{' '}
      {days === 1 ? 'for the last day of the month.' : short ? `for ${days} days.` : `for the next ${days} days of the month.`}
    </p>
  )
}

function Line({ sign, label, amount }: { sign: string; label: string; amount: number | null }) {
  return (
    <div className="flex items-center gap-3 py-2.5 text-body">
      <span aria-hidden="true" className="flex size-6 shrink-0 items-center justify-center rounded-full bg-surface-subtle text-label font-semibold text-text-muted">
        {sign}
      </span>
      <dt className="flex-1">{label}</dt>
      <dd className="font-semibold">{amount === null ? '—' : <Money amount={amount} className={sign === '=' && amount < 0 ? 'text-danger' : ''} />}</dd>
    </div>
  )
}
