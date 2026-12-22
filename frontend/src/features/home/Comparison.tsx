import { shortDay } from '../../design/dates'
import { Money } from '../../design/Money'
import type { TrendCategory, TrendMonth } from './useHome'

/** "↓ 14% less than your usual by Jan 28"; nothing when usual is zero, where a percent means nothing */
export function MonthComparison({ trend, today, className }: { trend: TrendMonth; today: string; className: string }) {
  const { change, usualMonth, isCurrent } = trend
  if (usualMonth === null) return <span className={`text-text-muted ${className}`}>Not enough history to compare yet</span>
  if (change === null) return null
  const percent = Math.round(Math.abs(change) * 100)
  const usual = isCurrent ? `your usual by ${shortDay(today, today)}` : 'your usual month'
  if (percent === 0) return <span className={`text-text-muted ${className}`}>Same as {usual}</span>
  return (
    <span className={`${change < 0 ? 'text-accent' : 'text-warning'} ${className}`}>
      {change < 0 ? `↓ ${percent}% less than ${usual}` : `↑ ${percent}% more than ${usual}`}
    </span>
  )
}

/** "$12.00 over usual"; a fixed cost under its usual this month may still be waiting to post, so nothing is said yet */
export function CategoryComparison({ category: c, waiting }: { category: TrendCategory; waiting: boolean }) {
  if (c.usual === null || c.usual <= 0 || c.difference === null || c.amount < 0) return null
  if (Math.abs(c.difference) < 1) return <span className="shrink-0 text-caption text-text-muted">As usual</span>
  if (c.difference < 0 && waiting) return null
  return (
    <span className={`shrink-0 text-caption font-medium ${c.difference < 0 ? 'text-accent' : 'text-warning'}`}>
      <Money amount={Math.abs(c.difference)} /> {c.difference < 0 ? 'under usual' : 'over usual'}
    </span>
  )
}
