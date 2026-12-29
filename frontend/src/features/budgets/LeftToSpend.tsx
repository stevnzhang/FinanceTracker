import { Money } from '../../design/Money'
import { PerDay } from './BudgetSummary'
import type { Budget } from './useBudget'

/** The amount left, or how much over, and under it what that is per day */
export function LeftToSpend({ budget, today }: { budget: Budget; today: string }) {
  const { leftToSpend: left, perDay } = budget
  if (left === null) return <span className="text-body text-text-muted">Set Everything Else to see it</span>
  const over = left < 0
  return (
    <>
      <span className={'text-figure leading-none font-bold ' + (over ? 'text-danger' : '')}>
        <Money amount={Math.abs(left)} />
        {over && <span className="ml-2 text-title">over</span>}
      </span>
      {!over && perDay !== null && <PerDay amount={perDay} today={today} className="text-label text-text-secondary" />}
    </>
  )
}
