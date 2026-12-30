import { useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import { CategoryIcon } from '../../design/CategoryIcon'
import { Checkbox } from '../../design/Checkbox'
import { DatePicker } from '../../design/DatePicker'
import { rangeLabel, shortDay } from '../../design/dates'
import { Donut, type Slice } from '../../design/Donut'
import { Icon } from '../../design/Icon'
import { iconOf } from '../../design/icons'
import { LoadError } from '../../design/LoadError'
import { Money } from '../../design/Money'
import { LIST_CARD, MORE_ROW } from '../../design/patterns'
import { SegmentedControl } from '../../design/SegmentedControl'
import { SLICE_OTHER, SLICES } from '../../design/slices'
import { Skeleton } from '../../design/Skeleton'
import { useIsDesktop } from '../../design/useIsDesktop'
import { BudgetStatus, Left } from '../budgets/BudgetStatus'
import { useBudget, type Budget } from '../budgets/useBudget'
import { DrillDown } from '../home/DrillDown'
import { GettingStarted } from '../home/HomePage'
import { transactionsLink, type Drill } from '../home/useHome'
import { useAccounts, useCategories, usePayees, useToday } from '../ledger/useLedger'
import type { Category } from '../quick-add/useQuickAddData'
import { RuleDialog } from '../rules/RuleDialog'
import type { RuleBody } from '../rules/useRules'
import { TagDot } from '../tags/TagChip'
import { useTags, type Tag } from '../tags/useTags'
import { FrequentList, FrequentRows } from './FrequentSpend'
import { NeedsCategory } from './NeedsCategory'
import { PeriodStrip } from './PeriodStrip'
import { periodLabel, previousLabel, useOpenList, usePeriod, useSpendingPeriods, useSpendingReport, type Shown, type SpendingReport } from './useSpending'

const ROW = 'flex w-full items-center gap-3 px-4 py-3 text-left text-text cursor-pointer hover:bg-surface-hover active:bg-surface-subtle'
const KINDS: { value: Shown; label: string }[] = [
  { value: 'Week', label: 'Week' },
  { value: 'Month', label: 'Month' },
  { value: 'Year', label: 'Year' },
  { value: 'Custom', label: 'Custom' },
]

const VIEWS: { value: 'categories' | 'tags'; label: string }[] = [
  { value: 'categories', label: 'Categories' },
  { value: 'tags', label: 'Tags' },
]

const SHOWN = 5
const FREQUENT_SHOWN = 3

/** What a list's transactions add up to, or null where only their count means something */
function amountOf(drill: Drill, data: SpendingReport): number | null {
  switch (drill.kind) {
    case 'income':
      return data.income
    case 'fixed':
      return data.bills
    case 'flexible':
      return data.spending
    case 'total':
      return data.bills + data.spending
    case 'uncategorized':
      return data.uncategorizedAmount
    case 'ignored':
      return data.ignoredAmount
    case 'transfers':
      return null
    case 'category':
      return data.categories.find((c) => c.categoryId === drill.id)?.amount ?? 0
    case 'tag':
      return data.tags.find((x) => x.tagId === drill.id)?.amount ?? 0
    case 'purchases':
      return data.frequent.find((f) => f.payeeId === drill.id)?.total ?? null
  }
}

/** Where the money of a week, month or year went: income and total spend, the categories, and what is left out */
export function SpendingPage() {
  const desktop = useIsDesktop()
  const today = useToday()
  const period = usePeriod(today)
  const { by } = period
  // Picked days have no bars, but any kind tells whether there is anything yet
  const periods = useSpendingPeriods(by === 'Custom' ? 'Month' : by, today)
  const report = useSpendingReport(by, period.day, period.to, today, period.includeBills)
  // Only a card on the phone, so the page neither waits for it nor fails with it
  const budget = useBudget(today.slice(0, 7), today)
  const accounts = useAccounts()
  const categories = useCategories()
  const payees = usePayees()
  const tags = useTags()
  const { list, frequentOpen, payeeId, openList, openFrequent, openPayee, closeList, closePayee } = useOpenList(period.includeBills)
  const [spendOpen, setSpendOpen] = useState(false)
  const [ruleFor, setRuleFor] = useState<Partial<RuleBody> | null>(null)

  const queries = [periods, report, accounts, categories, payees, tags]
  const title = desktop && <h1 className="text-title font-semibold">Spending</h1>
  if (queries.some((q) => q.isError && !q.data))
    return <LoadError busy={queries.some((q) => q.isFetching)} onRetry={() => queries.forEach((q) => q.isError && void q.refetch())} />
  if (!report.data || !accounts.data || !categories.data || !payees.data || !tags.data)
    return (
      <div className="flex flex-col gap-4 py-1 md:py-0">
        {title}
        <Skeleton className="h-12 w-full max-w-md" />
        <Skeleton className="h-48 w-full rounded-lg" />
        <Skeleton className="h-64 w-full rounded-lg" />
      </div>
    )
  const data = report.data
  if (periods.data?.length === 0)
    return (
      <div className="flex flex-col gap-4 py-1 md:py-0">
        {title}
        <GettingStarted hasAccounts={accounts.data.length > 0} />
      </div>
    )

  const names = new Map(categories.data.map((c) => [c.id, c]))
  const { from, to } = data
  const payeeNames = new Map(payees.data.map((p) => [p.id, p]))
  const purchases: Drill | null = payeeId ? { kind: 'purchases', id: payeeId, name: payeeNames.get(payeeId)?.name ?? 'No payee', bills: period.includeBills } : null
  const label = by === 'Custom' ? rangeLabel(from, to, today) : periodLabel(by, from, today)
  // A month is a month to the list; anything else is two days
  const listPeriod = by === 'Month' ? from.slice(0, 7) : { from, to }
  const open = (drill: Drill, row: ReactNode, key: string) => (
    <button key={key} type="button" onClick={() => openList(drill)} className={ROW}>
      {row}
    </button>
  )

  return (
    <div className="flex flex-col gap-4 pt-1 pb-4 md:gap-5 md:pt-0">
      {title}
      <div aria-busy={report.isPlaceholderData} className={'grid items-start gap-4 lg:grid-cols-3 lg:gap-x-7 ' + (report.isPlaceholderData ? 'opacity-60' : '')}>
        <div className="flex min-w-0 flex-col gap-4 lg:col-span-2">
          <div className="md:max-w-md">
            <SegmentedControl
              label="Period"
              options={KINDS}
              value={by}
              onChange={(next) => period.show(next === 'Custom' ? { by: next, day: from, to } : { by: next, day: to })}
            />
          </div>
          {by === 'Custom' ? (
            <div className="grid grid-cols-2 gap-2 md:max-w-md">
              <Day label="From" value={from} today={today} onChange={(day) => period.show({ day, to: day > to ? day : to })} />
              <Day label="To" value={to} today={today} onChange={(day) => period.show({ day: day < from ? day : from, to: day })} />
            </div>
          ) : periods.data ? (
            <PeriodStrip by={by} periods={periods.data} selected={from} today={today} onPick={(day) => period.show({ day })} />
          ) : (
            <Skeleton className="h-24 w-full rounded-lg" />
          )}

          <Titled title={label}>
            <div className={LIST_CARD + ' divide-y divide-divider'}>
              {open(
                { kind: 'income' },
                <>
                  <Total swatch="bg-accent-chart" label="Income" amount={data.income} />
                  <Icon name="chevronRight" size={18} className="text-chevron" />
                </>,
                'income',
              )}
              <button type="button" aria-expanded={spendOpen} onClick={() => setSpendOpen(!spendOpen)} className={ROW}>
                <Total swatch="bg-chart-today" label="Total spend" amount={data.bills + data.spending} />
                <Icon name="chevronDown" size={18} className={'text-chevron transition-transform ' + (spendOpen ? 'rotate-180' : '')} />
              </button>
              {spendOpen &&
                ([
                  ['fixed', 'Bills', data.bills],
                  ['flexible', 'Spending', data.spending],
                ] as const).map(([kind, name, amount]) =>
                  open(
                    { kind },
                    <>
                      <span className="flex-1 pl-5 text-body">{name}</span>
                      <Money amount={amount} className="text-body" />
                      <Icon name="chevronRight" size={18} className="text-chevron" />
                    </>,
                    kind,
                  ),
                )}
            </div>
          </Titled>

          {!desktop && by === 'Month' && from.slice(0, 7) === today.slice(0, 7) && budget.data && <BudgetCard budget={budget.data} today={today} />}

          <div className="flex items-center justify-between gap-3">
            <h2 className="px-0.5 text-heading font-semibold">Breakdown</h2>
            <label className="flex min-h-11 shrink-0 cursor-pointer items-center gap-2 text-body">
              <Checkbox checked={period.includeBills} onChange={(bills) => period.show({ bills })} />
              Include bills
            </label>
          </div>

          <div className="md:max-w-md">
            <SegmentedControl label="Breakdown by" options={VIEWS} value={period.view} onChange={(view) => period.show({ view })} />
          </div>
          {period.view === 'tags' ? (
            <Tags data={data} tags={tags.data} bills={period.includeBills} open={open} />
          ) : (
            <Categories data={data} names={names} previous={by === 'Custom' ? null : previousLabel(by, from, today)} open={open} />
          )}
        </div>

        <div className="flex min-w-0 flex-col gap-4">
          {data.uncategorizedCount > 0 && (
            <Titled title="Needs a category">
              <div className={LIST_CARD}>
                <NeedsCategory
                  count={data.uncategorizedCount}
                  from={from}
                  to={to}
                  today={today}
                  names={{ accounts: new Map(accounts.data.map((a) => [a.id, a])), categories: names, payees: payeeNames }}
                  onAll={() => openList({ kind: 'uncategorized' })}
                  onAddRule={setRuleFor}
                />
              </div>
            </Titled>
          )}

          {data.frequent.length > 0 && (
            <Titled title="Frequent spend">
              <div className={LIST_CARD + ' divide-y divide-divider'}>
                <FrequentRows rows={data.frequent.slice(0, FREQUENT_SHOWN)} payees={payeeNames} onOpen={openPayee} className="px-4" />
                {data.frequent.length > FREQUENT_SHOWN && (
                  <button type="button" onClick={openFrequent} className={MORE_ROW}>
                    See all {data.frequent.length}
                  </button>
                )}
              </div>
            </Titled>
          )}

          {data.largest.length > 0 && (
            <Titled title="Largest purchases">
              <ul className={LIST_CARD + ' divide-y divide-divider'}>
                {data.largest.map((p) => {
                  const category = names.get(p.categoryId ?? '')
                  return (
                    <li key={p.transactionId} className="flex items-center gap-3 px-4 py-3">
                      <CategoryIcon icon={category ? iconOf(category) : 'unknown'} kind={category ? 'expense' : 'unknown'} />
                      <span className="flex min-w-0 flex-1 flex-col">
                        <span className="truncate text-body font-medium">{payeeNames.get(p.payeeId ?? '')?.name ?? 'No payee'}</span>
                        <span className="truncate text-caption text-text-muted">
                          {shortDay(p.date, today)} · {p.isSplit ? 'Split' : (category?.name ?? 'Uncategorized')}
                        </span>
                      </span>
                      <Money amount={p.amount} className="text-body font-semibold" />
                    </li>
                  )
                })}
              </ul>
            </Titled>
          )}

          {(data.ignoredCount > 0 || data.transferCount > 0) && (
            <Titled title="Not counted as spending">
              <div className={LIST_CARD + ' divide-y divide-divider'}>
                {data.ignoredCount > 0 &&
                  open(
                    { kind: 'ignored' },
                    <>
                      <span className="flex-1 text-body font-medium">
                        Ignored <span className="text-caption font-normal text-text-muted">{countOf(data.ignoredCount)}</span>
                      </span>
                      <Money amount={data.ignoredAmount} className="text-body font-semibold" />
                      <Chevron />
                    </>,
                    'ignored',
                  )}
                {data.transferCount > 0 &&
                  open(
                    { kind: 'transfers' },
                    <>
                      <span className="flex-1 text-body font-medium">
                        Transfers <span className="text-caption font-normal text-text-muted">{countOf(data.transferCount)}</span>
                      </span>
                      <Chevron />
                    </>,
                    'transfers',
                  )}
              </div>
            </Titled>
          )}
        </div>
      </div>
      <DrillDown
        drill={list}
        onClose={closeList}
        title={list?.kind === 'fixed' ? 'Bills' : list?.kind === 'flexible' ? 'Spending' : list?.kind === 'tag' ? tags.data.find((t) => t.id === list.id)?.name : undefined}
        amount={list && amountOf(list, data)}
        subtitle={label}
        link={list ? transactionsLink(list, listPeriod) : ''}
        from={from}
        to={to}
        today={today}
        categories={names}
      />
      <FrequentList open={frequentOpen} onClose={closeList} subtitle={label} rows={data.frequent} payees={payeeNames} onOpen={openPayee} />
      {/* After the list, so it opens over it */}
      <DrillDown
        drill={purchases}
        onClose={closePayee}
        amount={purchases && amountOf(purchases, data)}
        subtitle={label}
        link={purchases ? transactionsLink(purchases, listPeriod) : ''}
        from={from}
        to={to}
        today={today}
        categories={names}
      />
      {ruleFor && <RuleDialog initial={ruleFor} onClose={() => setRuleFor(null)} />}
    </div>
  )
}

type CategoriesProps = {
  data: SpendingReport
  names: Map<string, Category>
  /** What the changes compare with, such as "Nov"; null for picked days, which have none */
  previous: string | null
  open: (drill: Drill, row: ReactNode, key: string) => ReactNode
}

/** A donut of every category, then the largest few, the rest behind See more: each one's share of the total shown, how it changed and what it came to, largest first */
function Categories({ data, names, previous, open }: CategoriesProps) {
  const [all, setAll] = useState(false)
  if (data.categories.length === 0) return <p className={LIST_CARD + ' px-4 py-6 text-center text-body text-text-muted'}>No spending in this period</p>

  // A category with money back has no slice
  const parts = data.categories.filter((c) => c.amount > 0)
  const iconFor = (id: string | null) => (id ? iconOf(names.get(id)) : 'unknown')
  const nameOf = (id: string | null) => (id ? names.get(id)?.name : null) ?? 'Uncategorized'
  const slices: Slice[] = parts.slice(0, SLICES.length).map((c, i) => ({ key: c.categoryId ?? '', name: nameOf(c.categoryId), amount: c.amount, color: SLICES[i], icon: iconFor(c.categoryId) }))
  const rest = parts.slice(SLICES.length).reduce((sum, c) => sum + c.amount, 0)
  if (rest > 0) slices.push({ key: 'other', name: 'Other', amount: rest, color: SLICE_OTHER })
  const colorOf = (c: { categoryId: string | null; amount: number }) => (c.amount > 0 ? (slices.find((x) => x.key === (c.categoryId ?? ''))?.color ?? SLICE_OTHER) : undefined)

  return (
    <div className={LIST_CARD + ' divide-y divide-divider'}>
      {slices.length > 0 && (
        <div className="py-5">
          <Donut slices={slices}>
            {(slice) => (
              <>
                <span className="max-w-full truncate text-label text-text-muted">{slice?.name ?? 'Total'}</span>
                <Money amount={slice?.amount ?? data.total} className="text-title font-bold md:text-figure" />
                {previous !== null && slice?.key !== 'other' && (
                  <Compared change={slice ? (data.categories.find((c) => (c.categoryId ?? '') === slice.key)?.change ?? null) : data.totalChange} previous={previous} />
                )}
              </>
            )}
          </Donut>
        </div>
      )}
      {data.categories.slice(0, all ? undefined : SHOWN).map((c) => {
        const category = names.get(c.categoryId ?? '')
        // Money back reads as money in, so it carries a plus instead of a minus
        const back = c.amount < 0
        return open(
          c.categoryId ? { kind: 'category', id: c.categoryId } : { kind: 'uncategorized' },
          <>
            <CategoryIcon icon={iconFor(c.categoryId)} kind={c.categoryId ? 'expense' : 'unknown'} color={colorOf(c)} />
            <span className="flex min-w-0 flex-1 flex-col gap-0.5">
              <span className="flex items-baseline justify-between gap-2 text-body">
                <span className="min-w-0 truncate font-medium">{category?.name ?? 'Uncategorized'}</span>
                <Money amount={back ? -c.amount : c.amount} signed={back} className="font-semibold" />
              </span>
              <span className="flex justify-between gap-2 text-caption text-text-muted">
                <span>{back ? 'Money back' : c.share !== null && `${percent(c.share)} of total`}</span>
                <Change change={c.change} />
              </span>
            </span>
            <Chevron />
          </>,
          c.categoryId ?? 'uncategorized',
        )
      })}
      {data.categories.length > SHOWN && (
        <button type="button" aria-expanded={all} onClick={() => setAll(!all)} className={MORE_ROW}>
          {all ? 'See less' : 'See more'}
        </button>
      )}
    </div>
  )
}

type TagsProps = { data: SpendingReport; tags: Tag[]; bills: boolean; open: CategoriesProps['open'] }

/** Each tag's spending, largest first; a charge with two counts under both, so there is no total */
function Tags({ data, tags, bills, open }: TagsProps) {
  const rows = data.tags.flatMap((r) => {
    const tag = tags.find((t) => t.id === r.tagId)
    return tag ? [{ ...r, tag }] : []
  })
  if (rows.length === 0) return <p className={LIST_CARD + ' px-4 py-6 text-center text-body text-text-muted'}>No tagged spending in this period</p>
  return (
    <div className={LIST_CARD + ' divide-y divide-divider'}>
      {rows.map(({ tag, amount, count }) =>
        open(
          { kind: 'tag', id: tag.id, bills },
          <>
            <TagDot color={tag.color} />
            <span className="flex min-w-0 flex-1 flex-col gap-0.5">
              <span className="truncate text-body font-medium">{tag.name}</span>
              <span className="text-caption text-text-muted">{countOf(count)}</span>
            </span>
            <Money amount={amount < 0 ? -amount : amount} signed={amount < 0} className="text-body font-semibold" />
            <Chevron />
          </>,
          tag.id,
        ),
      )}
    </div>
  )
}

/** The change in the middle of the donut and what it compares with; nothing where a percent means nothing */
function Compared({ change, previous }: { change: number | null; previous: string }) {
  if (change === null) return null
  const size = Math.round(Math.abs(change) * 100)
  return (
    <span className="text-body text-balance text-text-muted">
      {size === 0 ? (
        `No change from ${previous}`
      ) : (
        <>
          <span className={'font-semibold ' + (change < 0 ? 'text-accent' : 'text-warning')}>
            {change < 0 ? '↓' : '↑'} {size}%
          </span>{' '}
          from {previous}
        </>
      )}
    </span>
  )
}

/** "↑ 12%" against the period before; nothing where a percent means nothing */
function Change({ change }: { change: number | null }) {
  if (change === null) return null
  const size = Math.round(Math.abs(change) * 100)
  if (size === 0) return <span>No change</span>
  return <span className={'font-medium ' + (change < 0 ? 'text-accent' : 'text-warning')}>{change < 0 ? `↓ ${size}% less` : `↑ ${size}% more`}</span>
}

const percent = (share: number) => (share < 0.01 ? '<1%' : `${Math.round(share * 100)}%`)

const countOf = (count: number) => `${count} ${count === 1 ? 'transaction' : 'transactions'}`

function Total({ swatch, label, amount }: { swatch: string; label: string; amount: number }) {
  return (
    <>
      <span aria-hidden="true" className={'size-2.5 rounded-full ' + swatch} />
      <span className="flex-1 text-body font-medium">{label}</span>
      <Money amount={amount} className="text-body font-semibold" />
    </>
  )
}

function Day({ label, value, today, onChange }: { label: string; value: string; today: string; onChange: (day: string) => void }) {
  return (
    <DatePicker title={label} value={value} today={today} max={today} onChange={onChange}>
      {(trigger) => (
        <button
          {...trigger}
          type="button"
          className="flex h-11 cursor-pointer items-center justify-between gap-2 rounded-md border border-border-control bg-surface px-3 text-body"
        >
          <span className="text-text-muted">{label}</span>
          {shortDay(value, today)}
        </button>
      )}
    </DatePicker>
  )
}

/** How this month's budget is doing, which opens Budget */
function BudgetCard({ budget, today }: { budget: Budget; today: string }) {
  const { leftToSpend: left, bills } = budget
  if (left === null || bills.remaining === null) return null
  return (
    <Link to="/budget" className={LIST_CARD + ' flex items-center gap-3 p-4 text-text no-underline active:bg-surface-subtle'}>
      <span className="flex min-w-0 flex-1 flex-col gap-2">
        <BudgetStatus budget={budget} today={today} />
        <span className="flex flex-col gap-1 border-t border-divider pt-2 text-label">
          <span className="flex justify-between">
            <span className="text-text-muted">Spending</span>
            <Left amount={left} />
          </span>
          <span className="flex justify-between">
            <span className="text-text-muted">Bills</span>
            <Left amount={bills.remaining} />
          </span>
        </span>
      </span>
      <Icon name="chevronRight" size={18} className="text-chevron" />
    </Link>
  )
}

function Titled({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="flex flex-col gap-2">
      <h2 className="px-0.5 text-heading font-semibold">{title}</h2>
      {children}
    </section>
  )
}

const Chevron = () => (
  <span aria-hidden="true" className="text-title text-chevron md:hidden">
    ›
  </span>
)
