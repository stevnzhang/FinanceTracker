import { useState, type ReactNode } from 'react'
import { Button } from '../../design/Button'
import { monthLabel, monthShort, rangeLabel } from '../../design/dates'
import { Dialog } from '../../design/Dialog'
import { FilterPill } from '../../design/FilterPill'
import { Icon } from '../../design/Icon'
import { SHEET_FOOTER } from '../../design/patterns'
import { Picker } from '../../design/Picker'
import { CategoryGrid } from '../quick-add/CategoryGrid'
import { TagDot } from '../tags/TagChip'
import type { Category } from '../quick-add/useQuickAddData'
import { REVIEW_OPTIONS, TYPE_OPTIONS, useFilterChoices, type SetFilters } from './useFilterChoices'
import { useTransactionMonths, useTransactionTotals, type Filters, type SortOrder } from './useTransactions'

const SORTS: { value: SortOrder; label: string; short: string }[] = [
  { value: 'newest', label: 'Newest first', short: 'Newest' },
  { value: 'oldest', label: 'Oldest first', short: 'Oldest' },
  { value: 'high', label: 'Amount: High to Low', short: 'Largest' },
  { value: 'low', label: 'Amount: Low to High', short: 'Smallest' },
]

type PhoneFilterBarProps = { filters: Filters; sort: SortOrder; set: SetFilters; today: string }

/** Phone: Month on the left, Sort and Filter on the right, each opening its own sheet */
export function PhoneFilterBar({ filters, sort, set, today }: PhoneFilterBarProps) {
  const months = useTransactionMonths(today)
  const [filtering, setFiltering] = useState(false)
  const chosen = [filters.type, filters.account, filters.category, filters.tag, filters.review].filter((f) => f !== null).length
  const sortRow = SORTS.find((s) => s.value === sort) ?? SORTS[0]
  // A range of days, as from Spending, shows as one more choice
  const range = filters.from || filters.to ? rangeLabel((filters.from ?? filters.to)!, (filters.to ?? filters.from)!, today) : null
  const month = range ?? (filters.month ? monthLabel(`${filters.month}-01`) : 'All months')

  return (
    <div className="flex items-center justify-between gap-2">
      <Picker
        title="Month"
        options={[
          { value: 'all', label: 'All months' },
          ...(range ? [{ value: 'range', label: range }] : []),
          ...months.map((m) => ({ value: m, label: monthLabel(`${m}-01`) })),
        ]}
        value={range ? 'range' : (filters.month ?? 'all')}
        onChange={(m) => m !== 'range' && set({ month: m === 'all' ? null : m })}
      >
        {(trigger) => (
          <FilterPill {...trigger} on={range !== null || filters.month !== null} aria-label={`Month: ${month}`}>
            {range ?? (filters.month ? monthShort(`${filters.month}-01`) : 'All months')}
            <Icon name="chevronDown" size={16} />
          </FilterPill>
        )}
      </Picker>
      <div className="flex gap-2">
        <Picker title="Sort" options={SORTS} value={sort} onChange={(s) => set({ sort: s })}>
          {(trigger) => (
            <FilterPill {...trigger} on={sort !== 'newest'} aria-label={`Sort: ${sortRow.label}`}>
              <Icon name="sortOrder" size={16} />
              {sortRow.short}
            </FilterPill>
          )}
        </Picker>
        <FilterPill on={chosen > 0} aria-haspopup="dialog" onClick={() => setFiltering(true)}>
          <Icon name="filter" size={16} />
          {chosen ? `Filter · ${chosen}` : 'Filter'}
        </FilterPill>
      </div>
      <FilterSheet open={filtering} onClose={() => setFiltering(false)} filters={filters} set={set} chosen={chosen} />
    </div>
  )
}

type FilterSheetProps = { open: boolean; onClose: () => void; filters: Filters; set: SetFilters; chosen: number }

// The grid's first cell, which clears the category
const ALL = { id: '', name: 'All', icon: 'all' } as Category

/** Type, Review, Account and Category; each choice applies at once, and the footer shows how many match */
function FilterSheet({ open, onClose, filters, set, chosen }: FilterSheetProps) {
  const choices = useFilterChoices(filters, set)
  const totals = useTransactionTotals(filters)
  const count = totals.data?.count

  return (
    <Dialog
      open={open}
      onClose={onClose}
      title="Filter"
      fullHeight
      action={
        chosen > 0 && (
          <Button variant="quiet" onClick={() => set({ type: null, account: null, category: null, tag: null, review: null })}>
            Clear
          </Button>
        )
      }
    >
      <div className="flex flex-col gap-6">
        <Section label="Type">
          <FilterPill on={filters.type === null} aria-pressed={filters.type === null} onClick={() => choices.pickType(null)}>
            All
          </FilterPill>
          {TYPE_OPTIONS.map((t) => (
            <FilterPill key={t.value} on={filters.type === t.value} aria-pressed={filters.type === t.value} onClick={() => choices.pickType(t.value)}>
              {t.label}
            </FilterPill>
          ))}
        </Section>
        <Section label="Review">
          <FilterPill on={filters.review === null} aria-pressed={filters.review === null} onClick={() => set({ review: null })}>
            All
          </FilterPill>
          {REVIEW_OPTIONS.map((r) => (
            <FilterPill key={r.value} on={filters.review === r.value} aria-pressed={filters.review === r.value} onClick={() => set({ review: r.value })}>
              {r.label}
            </FilterPill>
          ))}
        </Section>
        <Section label="Account">
          <FilterPill on={filters.account === null} aria-pressed={filters.account === null} onClick={() => set({ account: null })}>
            All
          </FilterPill>
          {choices.accounts.map((a) => (
            <FilterPill key={a.id} on={filters.account === a.id} aria-pressed={filters.account === a.id} onClick={() => set({ account: a.id })}>
              {a.label}
            </FilterPill>
          ))}
        </Section>
        {(choices.tags.length > 0 || filters.tag) && (
          <Section label="Tag">
            <FilterPill on={filters.tag === null} aria-pressed={filters.tag === null} onClick={() => set({ tag: null })}>
              All
            </FilterPill>
            {choices.tags.map((t) => (
              <FilterPill key={t.id} on={filters.tag === t.id} aria-pressed={filters.tag === t.id} onClick={() => set({ tag: t.id })}>
                <TagDot color={t.color} />
                {t.name}
              </FilterPill>
            ))}
          </Section>
        )}
        <CategoryGrid
          groups={[
            { categories: [ALL] },
            ...(choices.spending.length ? [{ label: 'Spending', categories: choices.spending }] : []),
            ...(choices.income.length ? [{ label: 'Income', income: true, categories: choices.income }] : []),
            ...(choices.neither.length ? [{ label: 'Not spending', categories: choices.neither }] : []),
          ]}
          value={filters.category ?? ''}
          onChange={(id) => set({ category: id || null })}
        />
      </div>
      <div className={SHEET_FOOTER}>
        <Button size="large" onClick={onClose}>
          {count === undefined ? 'Show transactions' : `Show ${count} ${count === 1 ? 'transaction' : 'transactions'}`}
        </Button>
      </div>
    </Dialog>
  )
}

function Section({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div role="group" aria-label={label} className="flex flex-col gap-2.5">
      <span aria-hidden="true" className="text-label font-medium text-text-muted">
        {label}
      </span>
      <div className="flex flex-wrap gap-2">{children}</div>
    </div>
  )
}
