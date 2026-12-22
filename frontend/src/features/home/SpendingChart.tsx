import { BarChart } from '../../design/BarChart'
import { monthLabel, monthName, monthShort, shortDay } from '../../design/dates'
import { Money } from '../../design/Money'
import { moneyText } from '../../design/moneyText'
import { ShareBar } from '../../design/ShareBar'
import { useIsDesktop } from '../../design/useIsDesktop'
import type { Category } from '../quick-add/useQuickAddData'
import { MonthComparison } from './Comparison'
import type { TrendMonth } from './useHome'

const TOP = 3

type SpendingChartProps = {
  months: TrendMonth[]
  month: string
  today: string
  categories: Map<string, Category>
  /** Names what the bars show, for when no headline beside them does */
  titled: boolean
  onPick: (month: string) => void
}

/** Flexible spending month by month; the dashed line is the newest shown month's usual, so choosing a month never moves it */
export function SpendingChart({ months, month, today, categories, titled, onPick }: SpendingChartProps) {
  const desktop = useIsDesktop()
  const key = (m: TrendMonth) => m.month.slice(0, 7)
  const last = months.at(-1)
  const line = last?.usualMonth ?? null
  const first = months[0]
  const span = !first || !last || last.isCurrent ? 'Last 6 months' : `${monthShort(first.month)} – ${monthShort(last.month)}`
  const byToday = months.some((m) => (m.usualByToday ?? 0) > 0)
  const legend = (
    <span className="flex items-center gap-3.5 text-caption text-text-muted md:text-label">
      {line !== null && line > 0 && (
        <span className="flex items-center gap-1.5">
          <span aria-hidden="true" className="w-4 border-t border-dashed border-chart-usual" />
          Usual month
        </span>
      )}
      {byToday && (
        <span className="flex items-center gap-1.5">
          <span aria-hidden="true" className="h-0.5 w-3.5 rounded-full bg-chart-today" />
          Usual by {shortDay(today, today)}
        </span>
      )}
    </span>
  )

  return (
    <div className="flex flex-col gap-2.5 md:gap-3">
      <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1">
        <h2 className="text-label font-medium text-text-muted md:text-body">
          <span className={titled ? '' : 'sr-only'}>Flexible spending · </span>
          {span}
        </h2>
        {desktop && legend}
      </div>
      <BarChart
        bars={months.map((m) => ({
          key: key(m),
          label: monthName(m.month),
          amount: m.flexible,
          name: `${monthLabel(m.month)}, ${moneyText(m.flexible)}`,
          mark: m.usualByToday,
        }))}
        selected={month}
        line={line}
        onPick={onPick}
        preview={
          desktop
            ? (hovered) => {
                const trend = months.find((m) => key(m) === hovered)
                return trend && <MonthPreview trend={trend} showing={hovered === month} today={today} categories={categories} />
              }
            : undefined
        }
      />
      {!desktop && legend}
    </div>
  )
}

/** The card beside a hovered bar: that month's flexible spending, its top categories and what was saved */
function MonthPreview({ trend, showing, today, categories }: { trend: TrendMonth; showing: boolean; today: string; categories: Map<string, Category> }) {
  const flexible = trend.categories.filter((c) => !categories.get(c.categoryId ?? '')?.isFixed && c.amount > 0)
  const top = flexible.slice(0, TOP)
  const more = flexible.length - top.length

  return (
    <div className="flex flex-col gap-2.5">
      <div className="flex items-baseline justify-between">
        <span className="text-body font-semibold">{monthLabel(trend.month)}</span>
        <span className="text-caption text-text-muted">{trend.isCurrent ? 'So far' : showing ? 'Showing' : ''}</span>
      </div>
      <div className="flex flex-col">
        <Money amount={trend.flexible} className="text-title font-bold" />
        <MonthComparison trend={trend} today={today} className="text-micro" />
      </div>
      {top.length > 0 && (
        <div className="flex flex-col gap-2 border-t border-divider pt-2.5">
          {top.map((c) => (
            <div key={c.categoryId} className="flex flex-col gap-1">
              <span className="flex justify-between gap-2 text-label">
                <span className="truncate">{categories.get(c.categoryId ?? '')?.name ?? 'Uncategorized'}</span>
                <Money amount={c.amount} className="font-semibold" />
              </span>
              <ShareBar share={c.amount / top[0].amount} className="h-1" />
            </div>
          ))}
          {more > 0 && (
            <span className="text-caption text-text-muted">
              + {more} more {more === 1 ? 'category' : 'categories'}
            </span>
          )}
        </div>
      )}
      <div className="flex justify-between border-t border-divider pt-2 text-caption text-text-muted">
        <span>Saved</span>
        <Money amount={trend.saved} />
      </div>
    </div>
  )
}
