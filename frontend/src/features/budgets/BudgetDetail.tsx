import { useState, type ReactNode } from 'react'
import { CategoryIcon } from '../../design/CategoryIcon'
import { monthLabel, shortDay } from '../../design/dates'
import { Icon } from '../../design/Icon'
import { iconOf, type IconName } from '../../design/icons'
import { LoadError } from '../../design/LoadError'
import { Money } from '../../design/Money'
import { MonthBars } from '../../design/MonthBars'
import { LIST_CARD } from '../../design/patterns'
import { Picker } from '../../design/Picker'
import { Skeleton } from '../../design/Skeleton'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useCategories, usePayees } from '../ledger/useLedger'
import { ChargeEditor } from '../recurring/ChargeEditor'
import { RuleDialog } from '../rules/RuleDialog'
import type { RuleBody } from '../rules/useRules'
import { useBudgetDetail, type Part } from './useBudget'

type Sort = 'newest' | 'oldest' | 'highest' | 'lowest'

const SORTS: { value: Sort; label: string }[] = [
  { value: 'newest', label: 'Date: Newest' },
  { value: 'oldest', label: 'Date: Oldest' },
  { value: 'highest', label: 'Amount: Highest' },
  { value: 'lowest', label: 'Amount: Lowest' },
]

type BudgetDetailProps = {
  of: Part
  name: string
  icon: IconName
  month: string
  today: string
  backLabel: string
  onBack: () => void
  onMonth: (month: string) => void
  /** The ring card, or a way to add a budget where there is none */
  children?: ReactNode
}

/** One part of the budget: twelve months to choose from, its own ring, and what the chosen month adds up */
export function BudgetDetail({ of, name, icon, month, today, backLabel, onBack, onMonth, children }: BudgetDetailProps) {
  const detail = useBudgetDetail(of, month, today)
  const payees = usePayees()
  const categories = useCategories()
  const desktop = useIsDesktop()
  const [sort, setSort] = useState<Sort>('newest')
  const [open, setOpen] = useState<string | null>(null)
  const [ruleFor, setRuleFor] = useState<Partial<RuleBody> | null>(null)
  const data = detail.data
  const income = of.part === 'Income'
  const payeeNames = new Map(payees.data?.map((p) => [p.id, p.name]))
  const byId = new Map(categories.data?.map((c) => [c.id, c]))
  const sign = income ? 1 : -1
  // The server sends the newest first
  const order: Record<Sort, <T extends { amount: number }>(list: T[]) => T[]> = {
    newest: (list) => list,
    oldest: (list) => list.toReversed(),
    highest: (list) => list.toSorted((a, b) => sign * (b.amount - a.amount)),
    lowest: (list) => list.toSorted((a, b) => sign * (a.amount - b.amount)),
  }
  const title = month === today.slice(0, 7) ? 'This month' : monthLabel(`${month}-01`)

  let body: ReactNode
  if ((detail.isError && !data) || (payees.isError && !payees.data))
    body = (
      <LoadError
        busy={detail.isFetching || payees.isFetching}
        onRetry={() => {
          void detail.refetch()
          void payees.refetch()
        }}
      />
    )
  else if (!data || !payees.data) body = <Skeleton className="h-64 w-full rounded-lg" />
  else
    body = (
      <div aria-busy={detail.isPlaceholderData} className={'grid items-start gap-4 lg:grid-cols-3 lg:grid-rows-[auto_1fr] lg:gap-x-7 ' + (detail.isPlaceholderData ? 'opacity-60' : '')}>
        <div className={LIST_CARD + ' flex min-w-0 flex-col gap-3 p-4 lg:col-span-2'}>
          {!desktop && <h2 className="text-heading font-semibold">{title}</h2>}
          <MonthBars label="By month" months={data.months} selected={`${month}-01`} onSelect={(m) => onMonth(m.slice(0, 7))} />
        </div>
        <div className="flex min-w-0 flex-col gap-4 lg:col-start-3 lg:row-span-2 lg:row-start-1">
          {children}
          {desktop && (
          <section className="flex flex-col gap-2">
            <h2 className="px-0.5 text-heading font-semibold">Summary</h2>
            <dl className={LIST_CARD + ' divide-y divide-divider'}>
              <Fact label="Total transactions">{data.transactions.length}</Fact>
              <Fact label="Average transaction">{data.average === null ? '—' : <Money amount={data.average} />}</Fact>
              <Fact label="Largest transaction">{data.largest === null ? '—' : <Money amount={data.largest} />}</Fact>
              <Fact label="Total amount">
                <Money amount={data.total} />
              </Fact>
            </dl>
          </section>
          )}
        </div>
        <section className="flex min-w-0 flex-col gap-2 lg:col-span-2">
          <div className="flex items-center justify-between gap-3">
            <h2 className="px-0.5 text-heading font-semibold">Transactions</h2>
            {data.transactions.length > 1 && (
              <Picker title="Sort by" options={SORTS} value={sort} onChange={setSort} align="end">
                {(trigger) => (
                  <button
                    type="button"
                    aria-label={`Sort by ${SORTS.find((o) => o.value === sort)!.label}`}
                    className="flex h-11 cursor-pointer items-center gap-1.5 rounded-full bg-surface-subtle px-4 text-label font-medium hover:bg-surface-hover md:h-9"
                    {...trigger}
                  >
                    {SORTS.find((o) => o.value === sort)!.label.split(': ')[1]}
                    <Icon name="chevronDown" size={16} className="text-chevron" />
                  </button>
                )}
              </Picker>
            )}
          </div>
          <div className={LIST_CARD + ' divide-y divide-divider'}>
            {data.transactions.length === 0 && <p className="px-4 py-3 text-body text-text-muted">No transactions</p>}
            {order[sort](data.transactions).map((t) => (
              <button
                key={t.transactionId}
                type="button"
                onClick={() => setOpen(t.transactionId)}
                className="flex min-h-14 w-full cursor-pointer items-center gap-3 px-4 py-2 text-left text-body text-text hover:bg-surface-hover"
              >
                <CategoryIcon icon={iconOf(byId.get(t.categoryId ?? ''))} kind={income ? 'income' : 'expense'} size="row" />
                <span className="flex min-w-0 flex-1 flex-col">
                  <span className="truncate font-medium">{payeeNames.get(t.payeeId ?? '') ?? 'No payee'}</span>
                  <span className="text-label text-text-muted">{shortDay(t.date, today)}</span>
                </span>
                {/* Money going the usual way needs no sign, so only a refund has one */}
                <Money amount={Math.abs(t.amount)} signed={!income && t.amount > 0} className="font-semibold" />
                <span aria-hidden="true" className="text-title text-chevron">
                  ›
                </span>
              </button>
            ))}
          </div>
        </section>
        {!desktop && (
          <p className={LIST_CARD + ' flex items-center justify-between px-4 py-3 text-body'}>
            <span className="text-text-muted">Total of transactions</span>
            <Money amount={data.total} className="font-semibold" />
          </p>
        )}
      </div>
    )

  return (
    <div className="flex flex-col gap-4 pb-4 md:gap-5">
      {desktop ? (
        <>
          <button type="button" onClick={onBack} className="flex min-h-11 cursor-pointer items-center self-start text-body font-medium text-accent">
            ‹ {backLabel}
          </button>
          <div className="flex items-center gap-3">
            <CategoryIcon icon={icon} kind={income ? 'income' : 'expense'} size="picker" />
            <div className="flex min-w-0 flex-col">
              <h1 className="text-title font-semibold break-words">{name}</h1>
              <span className="text-label text-text-muted">{monthLabel(`${month}-01`)}</span>
            </div>
          </div>
        </>
      ) : (
        <header className="grid h-header grid-cols-[2.75rem_minmax(0,1fr)_2.75rem] items-center">
          <button type="button" aria-label={`Back to ${backLabel}`} onClick={onBack} className="-ml-2 flex size-11 cursor-pointer items-center justify-center text-title text-accent">
            ‹
          </button>
          <h1 className="flex min-w-0 items-center justify-center gap-2 text-title font-semibold">
            <Icon name={icon} size={22} className="shrink-0 text-accent" />
            <span className="truncate">{name}</span>
          </h1>
        </header>
      )}
      {body}
      {open && <ChargeEditor key={open} id={open} onClose={() => setOpen(null)} onAddRule={setRuleFor} />}
      {ruleFor && <RuleDialog initial={ruleFor} onClose={() => setRuleFor(null)} onSaved={() => setOpen(null)} />}
    </div>
  )
}

function Fact({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex items-center justify-between gap-3 px-4 py-3 text-body">
      <dt className="text-text-muted">{label}</dt>
      <dd className="font-semibold">{children}</dd>
    </div>
  )
}
