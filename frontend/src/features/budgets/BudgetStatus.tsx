import { daysInMonth } from '../../design/dates'
import { Money } from '../../design/Money'
import type { Budget } from './useBudget'

/** How a month's budget is doing in a few words, over what is left of bills and spending together */
export function BudgetStatus({ budget, today }: { budget: Budget; today: string }) {
  const { total, leftToSpend, spendingBudget, flexibleSpent } = budget
  if (total.remaining === null || leftToSpend === null || spendingBudget === null) return null
  const over = total.remaining < 0 || leftToSpend < 0
  const isCurrent = budget.month.slice(0, 7) === today.slice(0, 7)
  // Bills come early in a month, so only spending is held against the days gone
  const ahead = flexibleSpent > (spendingBudget * Number(today.slice(8))) / daysInMonth(today.slice(0, 7))
  const [word, color] = over ? ['over', 'text-danger'] : ahead ? ['going fast', 'text-warning'] : ['looking good', 'text-accent']
  return (
    <span className="flex flex-col gap-0.5">
      <span className="text-body">
        {isCurrent ? (
          <>
            Your budget is <span className={'font-semibold ' + color}>{word}</span>
          </>
        ) : (
          `You ${over ? 'went over' : 'stayed within'} budget`
        )}
      </span>
      <Left amount={total.remaining} className="text-figure leading-tight font-bold" />
    </span>
  )
}

/** "$20.00 left", or "$20.00 over" in red */
export function Left({ amount, className = '' }: { amount: number; className?: string }) {
  return (
    <span className={className + (amount < 0 ? ' text-danger' : '')}>
      <Money amount={Math.abs(amount)} /> {amount < 0 ? 'over' : 'left'}
    </span>
  )
}
