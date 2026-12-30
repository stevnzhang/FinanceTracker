import { Button } from '../../design/Button'
import { monthLabel, rangeLabel } from '../../design/dates'
import { FilterChip, type FilterGroup } from '../../design/FilterChip'
import { iconOf } from '../../design/icons'
import { type Category } from '../quick-add/useQuickAddData'
import { REVIEW_OPTIONS, TYPE_OPTIONS, useFilterChoices, type SetFilters } from './useFilterChoices'
import { useTransactionMonths, type Filters } from './useTransactions'

type FilterBarProps = {
  filters: Filters
  today: string
  set: SetFilters
  narrowed: boolean
  onClear: () => void
}

/** Month, Type, Account and Category as chips over the table */
export function FilterBar({ filters, today, set, narrowed, onClear }: FilterBarProps) {
  const months = useTransactionMonths(today)
  const choices = useFilterChoices(filters, set)
  // A range of days, as from Spending, shows as one more choice
  const range = filters.from || filters.to ? rangeLabel((filters.from ?? filters.to)!, (filters.to ?? filters.from)!, today) : null
  const monthOptions = months.map((m) => ({ value: m, label: monthLabel(`${m}-01`) }))
  const option = (c: Category) => ({ value: c.id, label: c.name, icon: iconOf(c), income: c.kind === 'Income' })
  const categoryGroups: FilterGroup<string>[] = [
    ...(choices.spending.length ? [{ label: 'Spending', options: choices.spending.map(option) }] : []),
    ...(choices.income.length ? [{ label: 'Income', income: true, options: choices.income.map(option) }] : []),
    ...(choices.neither.length ? [{ label: 'Not spending', options: choices.neither.map(option) }] : []),
  ]

  return (
    <div className="flex flex-wrap items-center gap-2 text-label">
      <span className="mr-0.5 text-text-muted">Show</span>
      <FilterChip
        label="Month"
        allLabel="All months"
        groups={[{ options: range ? [{ value: 'range', label: range }, ...monthOptions] : monthOptions }]}
        value={range ? 'range' : filters.month}
        onChange={(month) => month !== 'range' && set({ month })}
      />
      <FilterChip label="Type" allLabel="All types" allShort="All" groups={[{ options: TYPE_OPTIONS }]} value={filters.type} onChange={choices.pickType} />
      <FilterChip
        label="Account"
        allLabel="All accounts"
        allShort="All"
        groups={[
          {
            options: choices.accounts.map((a) => ({ value: a.id, label: a.label })),
          },
        ]}
        value={filters.account}
        onChange={(account) => set({ account })}
      />
      <FilterChip
        label="Category"
        allLabel="All categories"
        allShort="All"
        groups={categoryGroups}
        value={filters.category}
        onChange={(category) => set({ category })}
      />
      {(choices.tags.length > 0 || filters.tag) && (
        <FilterChip
          label="Tag"
          allLabel="All tags"
          allShort="All"
          groups={[{ options: choices.tags.map((t) => ({ value: t.id, label: t.name })) }]}
          value={filters.tag}
          onChange={(tag) => set({ tag })}
        />
      )}
      <FilterChip
        label="Review"
        allLabel="All"
        groups={[{ options: REVIEW_OPTIONS }]}
        value={filters.review}
        onChange={(review) => set({ review })}
      />
      {narrowed && (
        <Button variant="quiet" size="small" onClick={onClear}>
          Clear
        </Button>
      )}
    </div>
  )
}
