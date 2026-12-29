import { useLayoutEffect, useRef, useState, type ReactNode } from 'react'
import { useSearchParams } from 'react-router'
import { finishedAmount, typedAmount } from '../../design/amount'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { Dialog } from '../../design/Dialog'
import { CellButton, CellInput, CellText } from '../../design/EditableCell'
import { Icon } from '../../design/Icon'
import { iconOf, type IconName } from '../../design/icons'
import { LoadError } from '../../design/LoadError'
import { Money } from '../../design/Money'
import { moneyText } from '../../design/moneyText'
import { MonthPicker } from '../../design/MonthPicker'
import { LIST_CARD } from '../../design/patterns'
import { Popover } from '../../design/Popover'
import { MiniRing } from '../../design/Ring'
import { Skeleton } from '../../design/Skeleton'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useToast } from '../../design/useToast'
import { useMonth } from '../home/useHome'
import { useCategories, useToday } from '../ledger/useLedger'
import type { Category } from '../quick-add/useQuickAddData'
import { useAttempt } from '../settings/useCategorySettings'
import { useTransactionMonths } from '../transactions/useTransactions'
import { AmountDialog, type AmountEdit } from './AmountDialog'
import { BudgetDetail } from './BudgetDetail'
import { BudgetPhone, RestList } from './BudgetPhone'
import { Left } from './BudgetStatus'
import { BudgetSummary } from './BudgetSummary'
import { SpendingHistory } from './SpendingHistory'
import { useBudget, useSetBudgetAmount, type Budget, type Part } from './useBudget'
import { useCurrentLimits, useSetLimit } from './useLimits'

const COLUMNS = 'grid grid-cols-[minmax(0,1fr)_repeat(3,6.5rem)_1.5rem] items-center gap-x-2 px-4 xl:grid-cols-[minmax(0,1fr)_repeat(3,8rem)_1.5rem]'

export type Row = {
  /** What its own screen is called in the address */
  key: string
  name: string
  icon: IconName
  of: Part
  budgeted: number | null
  actual: number
  remaining: number | null
  perDay?: number | null
  estimated?: boolean
  /** Money coming in, where more than budgeted is good news */
  income?: boolean
  removeLabel?: string
  /** Missing on a total, which is only shown */
  save?: (amount: number | null) => Promise<() => Promise<void>>
}

const SPENDING = 'spending'
const REST = 'everything-else'
const NONE = 'uncategorized'

/** A month's budget: what is left to spend, income and bills, each limited category and everything else, then what is left for savings; each opens a screen of its own */
export function BudgetPage() {
  const desktop = useIsDesktop()
  const today = useToday()
  const { month, isCurrent } = useMonth(today)
  const months = useTransactionMonths(today)
  const budget = useBudget(month, today)
  const categories = useCategories()
  const { usualOf } = useCurrentLimits()
  const setLimit = useSetLimit()
  const setAmount = useSetBudgetAmount()
  const toast = useToast()
  const { attempt, problem } = useAttempt()
  const [params, setParams] = useSearchParams()
  const open = params.get('open')
  // Everything Else opens over the page, the others are screens of their own
  const detail = open && open !== REST
  const [edit, setEdit] = useState<AmountEdit | null>(null)
  const [adding, setAdding] = useState(false)
  const [managing, setManaging] = useState(false)

  const current = today.slice(0, 7)
  // Opened from Everything Else, so Back returns there whatever month is on show
  const fromRest = params.has('rest')
  const go = (changes: Record<string, string | null>, replace = false) =>
    setParams(
      (was) => {
        const next = new URLSearchParams(was)
        for (const [key, value] of Object.entries(changes)) {
          if (value) next.set(key, value)
          else next.delete(key)
        }
        return next
      },
      { replace },
    )
  const setMonth = (next: string) => next !== month && go({ month: next === current ? null : next }, !!detail)

  // A budget opens at its top, and the list comes back where it was left
  const scrolled = useRef(0)
  const show = (key: string | null, inRest = false) => {
    if (!detail) scrolled.current = window.scrollY
    go({ open: key, rest: inRest ? '1' : null }, !detail && (key === REST || key === null))
  }
  useLayoutEffect(() => {
    window.scrollTo(0, detail ? 0 : scrolled.current)
  }, [detail])

  /** Saves, then offers Undo */
  const change = async (row: Row, amount: number | null) => {
    if (!row.save) return
    const undo = await row.save(amount)
    toast(amount === null ? `${row.name}: ${row.removeLabel === 'Use estimate' ? 'back to the estimate' : 'budget removed'}` : `${row.name} set to ${moneyText(amount)}`, () =>
      void attempt(undo),
    )
  }
  const openEditor = (row: Row) =>
    setEdit({
      title: row.name,
      amount: row.budgeted,
      of: row.of,
      removeLabel: row.budgeted === null || row.estimated ? undefined : row.removeLabel,
      save: (amount) => change(row, amount),
    })

  const basic = (kind: 'Income' | 'Bills' | 'EverythingElse', name: string, icon: IconName, line: Budget['income']): Row => ({
    key: kind === 'EverythingElse' ? REST : kind.toLowerCase(),
    name,
    icon,
    of: { part: kind },
    ...line,
    income: kind === 'Income',
    removeLabel: 'Use estimate',
    save: (amount) => setAmount(kind, amount),
  })
  const limitRow = (c: Category, line?: Budget['categories'][number]): Row => ({
    key: c.id,
    name: c.name,
    icon: iconOf(c),
    of: { part: 'Category', categoryId: c.id },
    budgeted: line?.budgeted ?? null,
    actual: line?.actual ?? 0,
    remaining: line?.remaining ?? null,
    perDay: line?.perDay,
    removeLabel: 'Remove budget',
    save: (amount) => setLimit(c.id, amount),
  })
  /** One tap at what it usually costs, or the amount is asked for */
  const add = (c: Category) => {
    setAdding(false)
    const row = limitRow(c)
    const usual = Math.round((usualOf(c.id, c.isFixed) ?? 0) * 100) / 100
    if (usual > 0) void attempt(() => change(row, usual))
    else openEditor(row)
  }

  const failed = problem && (
    <p role="alert" className="text-label text-warning">
      Not saved: {problem}
    </p>
  )
  const editor = edit && <AmountDialog edit={edit} onClose={() => setEdit(null)} />
  const picker = <MonthPicker value={month} min={[months.at(-1) ?? current, month].sort()[0]} max={current} onChange={setMonth} />
  const frame = (body: ReactNode) => (
    <div className="flex w-full flex-col gap-3 pb-4 md:gap-5">
      <header className="flex h-header items-center justify-between gap-4 md:h-auto">
        <h1 className="text-title font-semibold">Budget</h1>
        {desktop
          ? picker
          : isCurrent && (
              <button
                type="button"
                aria-label="Change amounts"
                onClick={() => setManaging(true)}
                className="-mr-2 flex size-11 cursor-pointer items-center justify-center rounded-md text-text-secondary hover:bg-surface-hover"
              >
                <Icon name="settings" size={22} />
              </button>
            )}
      </header>
      {failed}
      {body}
      {editor}
    </div>
  )

  if ((budget.isError && !budget.data) || (categories.isError && !categories.data))
    return frame(
      <LoadError
        busy={budget.isFetching || categories.isFetching}
        onRetry={() => {
          void budget.refetch()
          void categories.refetch()
        }}
      />,
    )
  if (!budget.data || !categories.data)
    return frame(
      <div className="flex flex-col gap-4">
        <Skeleton className="h-64 w-full rounded-lg" />
        <Skeleton className="h-32 w-full rounded-lg" />
        <Skeleton className="h-48 w-full rounded-lg" />
      </div>,
    )

  const data = budget.data
  const byId = new Map(data.categories.map((c) => [c.categoryId, c]))
  const names = new Map(categories.data.map((c) => [c.id, c]))
  const basics = [basic('Income', 'Income', 'dollar', data.income), basic('Bills', 'Bills', 'receipt', data.bills)]
  const rest = basic('EverythingElse', 'Everything Else', 'coins', data.everythingElse)
  // In the order Settings lists them
  const limited = categories.data.filter((c) => byId.has(c.id)).map((c) => limitRow(c, byId.get(c.id)))
  const spending: Row = {
    key: SPENDING,
    name: 'Spending budget',
    icon: 'spending',
    of: { part: 'Spending' },
    budgeted: data.spendingBudget,
    actual: data.flexibleSpent,
    remaining: data.leftToSpend,
    perDay: data.perDay,
  }
  const addable = categories.data
    .filter((c) => c.kind === 'Expense' && !c.isFixed && !c.archived && !byId.has(c.id))
    .map((c) => ({ category: c, usual: usualOf(c.id, false) ?? 0 }))
    .sort((a, b) => b.usual - a.usual)

  const ring = (row: Row) =>
    desktop ? (
      <BudgetSummary label={row.key === 'bills' ? 'Bills budget' : 'Spending budget'} budgeted={row.budgeted} spent={row.actual} left={row.remaining} perDay={row.perDay ?? null} today={today} />
    ) : (
      <section aria-label="Budget" className={LIST_CARD + ' flex items-center gap-3 p-4 text-body'}>
        <MiniRing share={row.budgeted ? row.actual / row.budgeted : 0} over={(row.remaining ?? 0) < 0} />
        <span className="flex min-w-0 flex-1 flex-col">
          <Left amount={row.remaining ?? 0} className="font-semibold" />
          <span className="text-label text-text-muted">
            of <Money amount={row.budgeted ?? 0} />
          </span>
        </span>
        {/* Desktop changes it on the first screen, where the phone shows no amounts to change */}
        {isCurrent && row.save && (
          <Button variant="secondary" onClick={() => openEditor(row)}>
            Edit budget
          </Button>
        )}
      </section>
    )

  const category = names.get(open ?? '')
  const line = [...basics, spending, ...limited].find((r) => r.key === open)
  if (line || category || open === NONE) {
    const of: Part = line?.of ?? { part: 'Category', categoryId: category?.id ?? null }
    return (
      <>
        <BudgetDetail
          of={of}
          name={line === spending ? 'Spending' : line?.name ?? category?.name ?? 'Uncategorized'}
          icon={line?.icon ?? iconOf(category)}
          month={month}
          today={today}
          backLabel={fromRest ? 'Everything Else' : 'Budget'}
          onBack={() => show(fromRest ? REST : null)}
          onMonth={setMonth}
        >
          {line && !line.income && line.budgeted !== null && ring(line)}
          {!line && category && isCurrent && addable.some((a) => a.category.id === category.id) && (
            <Button variant="secondary" onClick={() => add(category)}>
              <Icon name="plus" size={18} />
              Add a budget
            </Button>
          )}
          {failed}
        </BudgetDetail>
        {editor}
      </>
    )
  }

  const rows = (list: Row[]) =>
    list.map((row) => <BudgetRow key={row.key} row={row} editable={isCurrent} onChange={change} onOpen={() => show(row.key)} today={today} attempt={attempt} />)

  const addButton = isCurrent && addable.length > 0 && (
    <Button variant="secondary" onClick={() => setAdding(true)}>
      <Icon name="plus" size={18} />
      Add budget
    </Button>
  )
  const addDialog = (
      <Dialog open={adding} onClose={() => setAdding(false)} title="Add budget">
        <div className="flex flex-col divide-y divide-divider">
          {addable.map(({ category: c, usual }) => (
            <div key={c.id} className="flex min-h-14 items-center gap-3 text-body">
              <CategoryIcon icon={iconOf(c)} size="row" />
              <span className="flex min-w-0 flex-1 flex-col">
                <span className="truncate font-medium">{c.name}</span>
                {usual > 0 && (
                  <span className="text-caption text-text-muted">
                    <Money amount={usual} /> average
                  </span>
                )}
              </span>
              <Button variant="secondary" aria-label={`Add ${c.name}`} onClick={() => add(c)}>
                Add
              </Button>
            </div>
          ))}
        </div>
      </Dialog>
  )
  const busy = budget.isPlaceholderData

  if (!desktop)
    return frame(
      <div aria-busy={busy} className={busy ? 'opacity-60' : ''}>
        <BudgetPhone
          budget={data}
          spending={{ ...spending, name: 'Spending' }}
          bills={basics[1]}
          limited={limited}
          rest={rest}
          names={names}
          month={month}
          today={today}
          restOpen={open === REST}
          onRest={() => show(open === REST ? null : REST)}
          onMonth={setMonth}
          onOpen={(row) => show(row.key)}
          onOpenInRest={(id) => show(id ?? NONE, true)}
        >
          {addButton}
        </BudgetPhone>
        {addDialog}
        <Dialog open={managing} onClose={() => setManaging(false)} title="Change amounts">
          <div className="flex flex-col divide-y divide-divider">
            {[...basics, ...limited, rest].map((row) => (
              <button
                key={row.key}
                type="button"
                onClick={() => {
                  setManaging(false)
                  openEditor(row)
                }}
                className="flex min-h-14 w-full cursor-pointer items-center gap-3 py-2 text-left text-body active:bg-surface-subtle"
              >
                <CategoryIcon icon={row.icon} kind={row.income ? 'income' : 'expense'} size="row" />
                <span className="flex min-w-0 flex-1 flex-col">
                  <span className="truncate font-medium">{row.name}</span>
                  {row.estimated && <span className="text-caption text-text-muted">Estimate</span>}
                </span>
                {row.budgeted === null ? <span className="font-semibold text-accent">Set</span> : <Money amount={row.budgeted} className="font-semibold" />}
                <Icon name="chevronRight" size={18} className="text-chevron" />
              </button>
            ))}
            <p className="flex min-h-14 items-center justify-between text-body text-text-muted">
              Left for savings
              {data.leftForSavings === null ? '—' : <Money amount={data.leftForSavings} className="font-semibold" />}
            </p>
          </div>
        </Dialog>
      </div>,
    )

  return frame(
    <div aria-busy={busy} className={'grid items-start gap-4 transition-opacity lg:grid-cols-3 lg:gap-x-7 ' + (busy ? 'opacity-60' : '')}>
      <div className="min-w-0 lg:col-start-3 lg:row-start-1">
        <BudgetSummary label="Spending budget" budgeted={data.spendingBudget} spent={data.flexibleSpent} left={data.leftToSpend} perDay={data.perDay} today={today} />
      </div>
      <div className="flex min-w-0 flex-col gap-4 lg:col-span-2 lg:col-start-1 lg:row-start-1">
        <Section title="Basics">{rows(basics)}</Section>
        <Section title="Categories">
          {rows([...limited, rest, spending])}
          <div className={COLUMNS + ' min-h-13 bg-surface-subtle py-2 text-body text-text-muted'}>
            <span className="font-medium">Left for savings</span>
            <span className="text-right">{data.leftForSavings === null ? '—' : <Money amount={data.leftForSavings} />}</span>
            <span className="text-right">
              <Money amount={data.savedSoFar} />
            </span>
          </div>
        </Section>
        {addButton}
      </div>
      {addDialog}
      <Dialog open={open === REST} onClose={() => show(null)} title="Everything Else">
        <RestList unbudgeted={data.unbudgeted} names={names} onOpen={(id) => show(id ?? NONE, true)} />
      </Dialog>
    </div>,
  )
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="flex flex-col gap-2">
      <div className={COLUMNS + ' text-caption font-semibold text-text-muted'}>
        <h2 className="-ml-3.5 text-heading text-text">{title}</h2>
        <span className="text-right">Budgeted</span>
        <span className="text-right">Actual</span>
        <span className="text-right">Remaining</span>
        <span />
      </div>
      <div className={LIST_CARD + ' divide-y divide-divider'}>{children}</div>
    </section>
  )
}

type BudgetRowProps = {
  row: Row
  editable: boolean
  today: string
  onChange: (row: Row, amount: number | null) => Promise<void>
  onOpen: () => void
  attempt: (change: () => Promise<void>) => Promise<boolean>
}

const nothing = () => {}

/** Desktop: the row opens its own screen and the budgeted amount on it changes in its cell, with the past months under it; a total is grey and only opens */
function BudgetRow({ row, editable, today, onChange, onOpen, attempt }: BudgetRowProps) {
  const [editing, setEditing] = useState(false)
  const { name, budgeted, actual, remaining, estimated, income } = row
  const total = !row.save
  const shown =
    budgeted !== null ? <Money amount={budgeted} /> : editable && !total ? <span className="font-semibold text-accent">Set</span> : <span className="text-text-muted">—</span>
  const percent = budgeted ? Math.max(0, Math.round((actual / budgeted) * 100)) : 0

  const commit = (text: string) => {
    setEditing(false)
    // Unchanged, or nothing that could be an amount
    if (text === (budgeted?.toFixed(2) ?? '') || (text.trim() !== '' && !/\d/.test(text))) return
    // Emptying a cell takes the amount away
    const amount = text.trim() === '' ? null : Number(finishedAmount(typedAmount(text)))
    void attempt(() => onChange(row, amount))
  }

  let cell: ReactNode
  if (!editable || total) cell = <CellText align="end">{shown}</CellText>
  else if (editing)
    cell = (
      <span className="relative flex">
        <CellInput aria-label={`Budget for ${name}`} align="end" inputMode="decimal" initial={budgeted?.toFixed(2) ?? ''} onCommit={commit} onCancel={() => setEditing(false)} />
        <Popover role="dialog" label={`Past months of ${name}`} align="end" width="w-100 p-4" takeFocus={false} onClose={nothing}>
          <SpendingHistory of={row.of} today={today} />
        </Popover>
      </span>
    )
  else
    cell = (
      <CellButton aria-label={`Budget for ${name}`} align="end" onClick={() => setEditing(true)}>
        {shown}
      </CellButton>
    )

  return (
    <div className={'group relative ' + (total ? 'bg-surface-subtle text-text-muted' : 'hover:bg-surface-hover')}>
      {/* Under the whole row, since the amount on it is a button of its own */}
      <button type="button" aria-label={`Open ${name}`} onClick={onOpen} className="absolute inset-0 cursor-pointer active:bg-surface-subtle" />
      <div className={COLUMNS + ' pointer-events-none relative min-h-13 py-2 text-body'}>
        <span className="flex min-w-0 items-center gap-1">
          <span className="flex min-w-0 flex-col">
            <span className="font-medium">{name}</span>
            {estimated && <span className="text-caption text-text-muted">Estimate</span>}
          </span>
          {editable && row.of.part === 'Category' && (
            <button
              type="button"
              aria-label={`Remove the budget for ${name}`}
              data-tooltip="Remove budget"
              onClick={() => void attempt(() => onChange(row, null))}
              className="pointer-events-auto flex size-8 shrink-0 cursor-pointer items-center justify-center rounded-md text-text-muted opacity-0 group-hover:opacity-100 hover:bg-surface-subtle hover:text-danger focus-visible:opacity-100"
            >
              <Icon name="trash" size={16} />
            </button>
          )}
        </span>
        <span className="pointer-events-auto -mr-2.5 min-w-0">{cell}</span>
        <span className="text-right">
          <Money amount={actual} />
        </span>
        <span className="flex flex-col items-end">
          {remaining === null ? (
            <span className="text-text-muted">—</span>
          ) : remaining >= 0 ? (
            <Money amount={remaining} />
          ) : income ? (
            <Money amount={-remaining} signed />
          ) : (
            <>
              <Money amount={-remaining} className="text-danger" />
              <span className="text-caption text-danger">over</span>
            </>
          )}
        </span>
        {budgeted !== null && (
          <span className="pointer-events-auto flex cursor-pointer" onClick={onOpen} data-tooltip={`You've ${income ? 'earned' : 'spent'} ${percent}% of what you've budgeted.`}>
            <MiniRing share={percent / 100} over={!income && remaining !== null && remaining < 0} />
          </span>
        )}
      </div>
    </div>
  )
}
