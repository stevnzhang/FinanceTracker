import { useId, useState, type ReactNode } from 'react'
import { Link, useNavigate } from 'react-router'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { monthLabel, monthShort } from '../../design/dates'
import { EmptyCard } from '../../design/EmptyCard'
import { Figure } from '../../design/Figure'
import { Icon } from '../../design/Icon'
import { SearchField } from '../../design/Input'
import { LoadError } from '../../design/LoadError'
import { Money } from '../../design/Money'
import { moneyText } from '../../design/moneyText'
import { MonthPicker } from '../../design/MonthPicker'
import { LIST_CARD } from '../../design/patterns'
import { Skeleton } from '../../design/Skeleton'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useSlashKey } from '../../design/useSlashKey'
import { typeIcon, type Account } from '../accounts/accountTypes'
import { NoAccounts } from '../accounts/NoAccounts'
import { useBalances } from '../accounts/useAccountData'
import { LeftToSpend } from '../budgets/LeftToSpend'
import { useBudget, type Budget } from '../budgets/useBudget'
import { useLimits } from '../budgets/useLimits'
import { ImportDialog } from '../import/ImportDialog'
import { useInboxCount } from '../inbox/useInbox'
import { RecurringCard } from '../recurring/RecurringCard'
import { useAccounts, useCategories, useToday } from '../ledger/useLedger'
import { useQuickAdd } from '../quick-add/useQuickAdd'
import { ReviewLink } from '../review/ReviewLink'
import { useNoteworthy } from '../review/useReview'
import { useTransactionMonths } from '../transactions/useTransactions'
import { CategorySpending } from './CategorySpending'
import { MonthComparison } from './Comparison'
import { DrillDown } from './DrillDown'
import { SpendingChart } from './SpendingChart'
import { transactionsLink, useMonth, useSummary, useTrend, type Drill, type Summary, type TrendMonth } from './useHome'

const CARD = 'rounded-xl border border-border bg-surface'

/** How one month is going: spending against the usual, income and saving, categories and account balances */
export function HomePage() {
  const desktop = useIsDesktop()
  const today = useToday()
  const { month, setMonth, isCurrent, from, to } = useMonth(today)
  const months = useTransactionMonths(today)
  const summary = useSummary(from, to)
  const trend = useTrend(month, today)
  const balances = useBalances(to)
  const limits = useLimits(month, today)
  const budget = useBudget(month, today)
  const accounts = useAccounts()
  const categories = useCategories()
  const waitingImports = useInboxCount({ from, to })
  // The review card is for this month only
  const reviewing = isCurrent
  const review = useNoteworthy(today, reviewing)
  const [drill, setDrill] = useState<Drill | null>(null)

  const current = today.slice(0, 7)
  // Nothing in any month yet, so there is none to pick, search or add up
  const blank = trend.data?.latestMonth === null
  const picker = blank ? (
    <span className="flex min-h-9 items-center text-title font-semibold">{monthLabel(`${current}-01`)}</span>
  ) : (
    <MonthPicker value={month} min={[months.at(-1) ?? current, month].sort()[0]} max={current} onChange={setMonth} />
  )
  const queries = [summary, trend, balances, limits, budget, accounts, categories, waitingImports, ...(reviewing ? [review] : [])]


  let body: ReactNode
  if (queries.some((q) => q.isError && !q.data))
    body = <LoadError busy={queries.some((q) => q.isFetching)} onRetry={() => queries.forEach((q) => q.isError && void q.refetch())} />
  else if (!summary.data || !trend.data || !balances.data || !limits.data || !budget.data || !accounts.data || !categories.data || waitingImports.data === undefined || (reviewing && !review.data)) body = <HomeSkeleton />
  else if (!trend.data.latestMonth)
    body = <GettingStarted hasAccounts={accounts.data.length > 0} />
  else {
    const names = new Map(categories.data.map((c) => [c.id, c]))
    const latest = trend.data.latestMonth.slice(0, 7)
    const shown = trend.data.months.find((m) => m.month.startsWith(month))
    const waiting = summary.isPlaceholderData || trend.isPlaceholderData || balances.isPlaceholderData || limits.isPlaceholderData || budget.isPlaceholderData
    const nothing = !shown?.categories.length && summary.data.income === 0 && summary.data.saved === 0
    const figures = nothing ? (
      <EmptyMonth month={month} onLatest={() => setMonth(latest)} />
    ) : (
      <Figures summary={summary.data} trend={shown} month={month} today={today} onOpen={setDrill} />
    )
    // Six months with nothing in them would only draw an empty frame
    const chart = trend.data.months.some((m) => m.categories.length > 0) && (
      <SpendingChart months={trend.data.months} month={month} today={today} categories={names} titled={nothing} onPick={setMonth} />
    )
    body = (
      <div aria-busy={waiting} className={'flex flex-col gap-4 transition-opacity md:gap-5 ' + (waiting ? 'opacity-60' : '')}>
        {desktop && reviewing && review.data && <ReviewLink desktop noteworthy={review.data.items.length} unreviewed={review.data.unreviewed} />}
        {desktop ? (
          <section className={CARD + ' grid gap-x-11 gap-y-6 px-7 py-6 lg:grid-cols-5'}>
            <div className={chart ? 'lg:col-span-2' : 'lg:col-span-5'}>{figures}</div>
            {chart && <div className="lg:col-span-3">{chart}</div>}
          </section>
        ) : (
          <>
            {reviewing && review.data && <ReviewLink noteworthy={review.data.items.length} unreviewed={review.data.unreviewed} />}
            <section className={CARD + ' p-4.5'}>{figures}</section>
            {chart && <section className={CARD + ' px-4.5 py-4'}>{chart}</section>}
          </>
        )}
        <BudgetCard budget={budget.data} today={today} month={month} isCurrent={isCurrent} />
        {waitingImports.data > 0 && <WaitingNote count={waitingImports.data} />}
        <div className="grid items-start gap-x-7 gap-y-4 lg:grid-cols-3">
          <section className="flex flex-col gap-2 md:gap-3 lg:col-span-2">
            <Heading title="Categories" to="/settings/categories" link="All categories" />
            <CategorySpending spending={shown?.categories ?? []} limits={limits.data} month={month} isCurrent={isCurrent} today={today} categories={names} onOpen={setDrill} />
          </section>
          <div className="flex flex-col gap-4">
            <section className="flex flex-col gap-2 md:gap-3">
              <Heading title="Accounts" note={isCurrent ? 'today' : `end of ${monthShort(to)}`} to="/accounts" link="All accounts" />
              <Balances accounts={accounts.data} balances={balances.data.accounts} />
            </section>
            <RecurringCard />
          </div>
        </div>
        {desktop && (
          <DrillDown
            drill={drill}
            onClose={() => setDrill(null)}
            amount={drill ? figure(drill, summary.data) : 0}
            subtitle={monthLabel(`${month}-01`)}
            link={drill ? transactionsLink(drill, month) : ''}
            from={from}
            to={to}
            today={today}
            categories={names}
          />
        )}
      </div>
    )
  }

  return (
    <div className="flex flex-col gap-3 pb-4 md:gap-5">
      <h1 className="sr-only">Home</h1>
      {desktop ? (
        <DesktopHeader blank={blank}>
          {picker}
          {!isCurrent && !blank && (
            <Button variant="quiet" onClick={() => setMonth(current)}>
              Back to this month
            </Button>
          )}
        </DesktopHeader>
      ) : (
        <header className="flex h-header items-center justify-between">
          {picker}
          {!blank && (
            <Link
              to="/transactions"
              state={{ search: true }}
              aria-label="Search"
              className="flex size-touch items-center justify-center rounded-full border border-border-control bg-surface text-text-secondary"
            >
              <Icon name="search" size={18} />
            </Link>
          )}
        </header>
      )}
      {body}
    </div>
  )
}

/** The month on the left; search, which opens Transactions on Enter, and Add transaction on the right, once there is something on Home */
function DesktopHeader({ blank, children }: { blank: boolean; children: ReactNode }) {
  const navigate = useNavigate()
  const quickAdd = useQuickAdd()
  const id = useId()
  const [q, setQ] = useState('')
  useSlashKey(id)

  if (blank) return <header className="flex items-center gap-2">{children}</header>
  return (
    <header className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2">
      <div className="flex items-center gap-2">{children}</div>
      <div className="flex items-center gap-2.5">
        <form
          role="search"
          onSubmit={(e) => {
            e.preventDefault()
            if (q.trim()) navigate(`/transactions?${new URLSearchParams({ q: q.trim() })}`)
          }}
        >
          <SearchField
            id={id}
            className="w-75"
            aria-label="Search transactions"
            aria-keyshortcuts="/"
            placeholder="Search payee, notes, amount"
            value={q}
            onChange={(e) => setQ(e.target.value)}
          />
        </form>
        <Button onClick={quickAdd}>
          <Icon name="plus" size={18} />
          Add transaction
        </Button>
      </div>
    </header>
  )
}

/** The figure that was clicked, as the server worked it out */
function figure(drill: Drill, s: Summary) {
  if (drill.kind === 'category') return s.spendingByCategory.find((c) => c.categoryId === drill.id)?.amount ?? 0
  return drill.kind === 'uncategorized' ? 0 : { flexible: s.flexibleSpending, fixed: s.fixedSpending, total: s.spending, income: s.income }[drill.kind]
}

type FiguresProps = { summary: Summary; trend: TrendMonth | undefined; month: string; today: string; onOpen: (drill: Drill) => void }

/** Flexible spending and how it compares, fixed and total under it, then income and what became of it */
function Figures({ summary: s, trend, month, today, onOpen }: FiguresProps) {
  const desktop = useIsDesktop()
  // Desktop opens the drawer; the phone opens Transactions
  const opens = (kind: 'fixed' | 'total' | 'income') => (desktop ? { onClick: () => onOpen({ kind }) } : { to: transactionsLink({ kind }, month) })
  const hero = <Money amount={s.flexibleSpending} className="text-hero leading-none font-bold" />
  const rate = s.savingsRate === null ? '—' : `${(s.savingsRate * 100).toFixed(1)}%`

  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-col items-start gap-1">
        <span className="text-label font-medium text-text-muted md:text-body">Flexible spending{trend?.isCurrent && ' so far'}</span>
        {desktop ? (
          <button
            type="button"
            aria-label={`Flexible spending, ${moneyText(s.flexibleSpending)}`}
            onClick={() => onOpen({ kind: 'flexible' })}
            className="-mx-2 flex cursor-pointer rounded-md px-2 py-1 hover:bg-surface-subtle"
          >
            {hero}
          </button>
        ) : (
          <Link
            to={transactionsLink({ kind: 'flexible' }, month)}
            aria-label={`Flexible spending, ${moneyText(s.flexibleSpending)}`}
            className="-mx-2 flex items-center gap-2 rounded-md px-2 py-1 text-text no-underline active:bg-surface-subtle"
          >
            {hero}
            <span aria-hidden="true" className="text-title text-chevron">
              ›
            </span>
          </Link>
        )}
        <span className="min-h-4.5">{trend && <MonthComparison trend={trend} today={today} className="text-label font-medium" />}</span>
      </div>
      <div className="flex flex-col gap-0.5">
        <SplitBar fixed={s.fixedSpending} total={s.spending} />
        <div className="flex justify-between">
          <Figure
            layout="inline"
            label={
              <span className="flex items-center gap-1.5">
                <span aria-hidden="true" className="size-2 rounded-full bg-border-control" />
                Fixed
              </span>
            }
            {...opens('fixed')}
          >
            <Money amount={s.fixedSpending} />
          </Figure>
          <Figure layout="inline" label="Total" {...opens('total')}>
            <Money amount={s.spending} />
          </Figure>
        </div>
      </div>
      <div className="grid grid-cols-2 gap-x-3 gap-y-1 border-t border-divider pt-2 md:grid-cols-1 md:gap-y-0 md:pt-3">
        <Figure label="Income" {...opens('income')}>
          <Money amount={s.income} />
        </Figure>
        <Figure label="Left over">
          <Money amount={s.leftOver} />
        </Figure>
        <Figure label={desktop ? 'Saved to savings & investments' : 'Saved'}>
          <Money amount={s.saved} className={s.saved > 0 ? 'text-accent' : ''} />
        </Figure>
        <Figure label="Savings rate">
          <span className="tabular-nums">{rate}</span>
        </Figure>
      </div>
    </div>
  )
}

/** A month with nothing counted, such as one between imports: says so and offers the newest month that has something */
function EmptyMonth({ month, onLatest }: { month: string; onLatest: () => void }) {
  return (
    <div className="flex h-full flex-col items-center justify-center gap-4 py-6 text-center">
      <p className="text-body text-text-muted">No spending or income in {monthLabel(`${month}-01`)}</p>
      <Button variant="secondary" onClick={onLatest}>
        Latest month with transactions
      </Button>
    </div>
  )
}

/** The month's Left to spend, which opens Budget */
function BudgetCard({ budget, today, month, isCurrent }: { budget: Budget; today: string; month: string; isCurrent: boolean }) {
  return (
    <Link to={isCurrent ? '/budget' : `/budget?month=${month}`} className={CARD + ' flex items-center gap-3 p-4.5 text-text no-underline hover:bg-surface-hover md:px-7'}>
      <span className="flex flex-1 flex-col items-start gap-1">
        <span className="text-label font-medium text-text-muted md:text-body">Budget · Left to spend</span>
        <LeftToSpend budget={budget} today={today} />
      </span>
      <span aria-hidden="true" className="text-title text-chevron">
        ›
      </span>
    </Link>
  )
}

/** What the Inbox holds from the month on show: imports not counted yet and bank charges without a category */
function WaitingNote({ count }: { count: number }) {
  return (
    <Link
      to="/inbox"
      className="flex min-h-11 items-center gap-2.5 rounded-lg border border-border bg-surface px-4 py-2.5 text-label text-text no-underline hover:bg-surface-hover"
    >
      <Icon name="inbox" size={18} className="shrink-0 text-text-muted" />
      <span className="flex-1">
        {count} {count === 1 ? 'transaction' : 'transactions'} to review
      </span>
      <span className="shrink-0 font-medium text-accent">
        Review in Inbox <span aria-hidden="true">›</span>
      </span>
    </Link>
  )
}

/** Fixed spending in grey, flexible in green */
function SplitBar({ fixed, total }: { fixed: number; total: number }) {
  const share = total > 0 ? Math.min(1, Math.max(0, fixed / total)) : 0
  return (
    <span aria-hidden="true" className="flex h-1.5 gap-0.5 overflow-hidden rounded-full md:h-2">
      {share > 0 && <span className="bg-border-control" style={{ width: `${share * 100}%` }} />}
      <span className={'flex-1 ' + (total > 0 ? 'bg-accent-chart' : 'bg-surface-subtle')} />
    </span>
  )
}

function Heading({ title, note, to, link }: { title: string; note?: string; to: string; link: string }) {
  return (
    <div className="flex items-baseline justify-between px-0.5">
      <h2 className="text-heading font-semibold">
        {title}
        {note && <span className="ml-2 text-label font-normal text-text-muted">{note}</span>}
      </h2>
      <Link to={to} className="text-label font-medium text-accent no-underline">
        {link} <span aria-hidden="true">›</span>
      </Link>
    </div>
  )
}

type BalancesProps = { accounts: Account[]; balances: { accountId: string; balance: number }[] }

/** Each open account's balance at the end of the month on show, or today; what a card owes is shown as a positive amount */
function Balances({ accounts, balances }: BalancesProps) {
  const tracked = accounts.filter((a) => !a.archived && a.trackedBy === 'Transactions')
  return (
    <div className={LIST_CARD + ' divide-y divide-divider'}>
      {tracked.map((a) => {
        const owes = a.class === 'Liability'
        const balance = balances.find((b) => b.accountId === a.id)?.balance ?? 0
        return (
          <Link key={a.id} to={`/accounts/${a.id}`} className="flex min-h-14 items-center gap-3 px-4 py-2 text-body text-text no-underline hover:bg-surface-hover">
            <CategoryIcon icon={typeIcon(a.type)} size="row" />
            <span className="flex min-w-0 flex-1 flex-col">
              <span className="truncate font-medium">{a.label}</span>
              {owes && <span className="text-caption text-text-muted">You owe</span>}
            </span>
            <Money amount={owes ? -balance || 0 : balance} className="font-semibold" />
            <span aria-hidden="true" className="text-title text-chevron md:hidden">
              ›
            </span>
          </Link>
        )
      })}
    </div>
  )
}

/** Before there is anything to add up: the one next thing to do */
export function GettingStarted({ hasAccounts }: { hasAccounts: boolean }) {
  const desktop = useIsDesktop()
  const quickAdd = useQuickAdd()
  const navigate = useNavigate()
  const waiting = useInboxCount().data ?? 0
  const [importing, setImporting] = useState(false)

  if (!hasAccounts) return <NoAccounts text="Nothing to show yet" />
  if (waiting > 0)
    return (
      <EmptyCard text="Confirm your imports to see them here">
        <Button onClick={() => navigate('/inbox')}>Review {waiting} in Inbox</Button>
      </EmptyCard>
    )
  return (
    <EmptyCard text="Nothing to show yet">
      {desktop ? (
        <Button onClick={() => setImporting(true)}>Import CSV</Button>
      ) : (
        <Button onClick={quickAdd}>
          <Icon name="plus" size={18} />
          Add transaction
        </Button>
      )}
      {importing && <ImportDialog onClose={() => setImporting(false)} />}
    </EmptyCard>
  )
}

/** The page's layout in grey while its figures load */
function HomeSkeleton() {
  return (
    <div className="flex flex-col gap-4 md:gap-5">
      <div className={CARD + ' grid gap-x-11 gap-y-6 p-4.5 md:px-7 md:py-6 lg:grid-cols-5'}>
        <div className="flex flex-col gap-4 lg:col-span-2">
          <Skeleton className="h-3.5 w-36" />
          <Skeleton className="h-11 w-48" />
          <Skeleton className="h-2 w-full" />
          <Skeleton className="h-4 w-full" />
          <Skeleton className="h-4 w-full" />
          <Skeleton className="h-4 w-full" />
        </div>
        <Skeleton className="h-30 w-full md:h-58 lg:col-span-3" />
      </div>
      <div className="grid gap-x-7 gap-y-4 lg:grid-cols-3">
        <div className="grid gap-3.5 lg:col-span-2 lg:grid-cols-2">
          <Skeleton className="h-32 w-full rounded-lg" />
          <Skeleton className="h-32 w-full rounded-lg" />
        </div>
        <Skeleton className="h-32 w-full rounded-lg" />
      </div>
    </div>
  )
}
