import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { Dialog } from '../../design/Dialog'
import { CellButton } from '../../design/EditableCell'
import { SearchField } from '../../design/Input'
import { LoadError } from '../../design/LoadError'
import { MenuOption } from '../../design/Menu'
import { Popover } from '../../design/Popover'
import { BANK_NAME_CHIP } from '../../design/patterns'
import { SkeletonRow } from '../../design/Skeleton'
import { SwipeRow } from '../../design/SwipeRow'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useToast } from '../../design/useToast'
import { iconOf } from '../../design/icons'
import { checked } from '../ledger/apiResult'
import { useCategories, usePayees } from '../ledger/useLedger'
import { CategoryGrid } from '../quick-add/CategoryGrid'
import type { Run } from './CategoryParts'
import { isManaged, type Category } from './useCategorySettings'

type Payee = components['schemas']['PayeeResponse']
type Pick = (p: Payee, category: Category) => void
type Remove = (p: Payee) => Promise<boolean>

export function PayeesSection() {
  const payees = usePayees()
  const categories = useCategories()
  const desktop = useIsDesktop()
  const toast = useToast()
  const queryClient = useQueryClient()
  const [query, setQuery] = useState('')
  const [problem, setProblem] = useState<string | null>(null)
  const [opened, setOpened] = useState<string | null>(null)

  const run: Run = async (change) => {
    setProblem(null)
    try {
      await change()
      return true
    } catch (error) {
      setProblem((error as Error).message)
      return false
    }
  }

  if (payees.isError || categories.isError)
    return (
      <LoadError
        className="py-3"
        busy={payees.isFetching || categories.isFetching}
        onRetry={() => {
          void payees.refetch()
          void categories.refetch()
        }}
      />
    )
  if (!payees.data || !categories.data) return <SkeletonRow />

  const choices = categories.data.filter(isManaged)
  const q = query.trim().toLowerCase()
  // Payees that stand for your own accounts are transfers, which have no category
  const shown = payees.data.filter(
    (p) => !p.archived && p.transferAccountId === null && (!q || p.name.toLowerCase().includes(q) || p.bankNames.some((b) => b.toLowerCase().includes(q))),
  )
  const categoryOf = (p: Payee) => choices.find((c) => c.id === p.defaultCategoryId)

  const setUsual = async (p: Payee, categoryId: string | null) => {
    checked(await api.PUT('/api/payees/{id}', { params: { path: { id: p.id } }, body: { name: p.name, defaultCategoryId: categoryId } }))
    await queryClient.invalidateQueries()
  }
  const pick: Pick = async (p, c) => {
    if (c.id === p.defaultCategoryId) return
    if (await run(() => setUsual(p, c.id)))
      toast(`${p.name} → ${c.name} from now on`, () => void run(() => setUsual(p, categoryOf(p)?.id ?? null)))
  }
  // Kept as archived, so past transactions still show its name
  const remove: Remove = async (p) => {
    const change = (action: 'archive' | 'restore') =>
      run(async () => {
        checked(await api.POST(`/api/payees/{id}/${action}`, { params: { path: { id: p.id } } }))
        await queryClient.invalidateQueries()
      })
    const done = await change('archive')
    if (done) toast(`Deleted ${p.name}`, () => void change('restore'))
    return done
  }

  return (
    <div className="flex flex-col">
      {problem && (
        <p role="alert" className="px-3.5 py-2 text-label text-warning md:px-0">
          {problem}
        </p>
      )}
      <div className="border-b border-divider p-3 md:border-0 md:p-0 md:pb-3">
        <SearchField aria-label="Search payees" placeholder="Search payees or bank names" value={query} onChange={(e) => setQuery(e.target.value)} />
      </div>
      {desktop && shown.length > 0 && (
        <div className="grid h-8 grid-cols-[minmax(0,1fr)_minmax(0,1.4fr)_220px_64px] items-end gap-x-4 border-t border-border pb-1.5 text-caption font-semibold text-text-muted">
          <span>Payee</span>
          <span>Bank names it matches</span>
          <span>Usual category</span>
        </div>
      )}
      {shown.map((p) =>
        desktop ? (
          <DesktopPayeeRow key={p.id} payee={p} category={categoryOf(p)} choices={choices} onPick={pick} onRemove={remove} />
        ) : (
          <PhonePayeeRow key={p.id} payee={p} category={categoryOf(p)} onOpen={() => setOpened(p.id)} onRemove={remove} />
        ),
      )}
      {!desktop && <PayeeSheet payee={payees.data.find((p) => p.id === opened) ?? null} choices={choices} onPick={pick} onRemove={remove} onClose={() => setOpened(null)} />}
      {shown.length === 0 && <p className="px-3.5 py-4 text-body text-text-muted md:px-0">No payees match.</p>}
    </div>
  )
}

type RowProps = { payee: Payee; category: Category | undefined; choices: Category[]; onPick: Pick; onRemove: Remove }

/** Desktop: Delete shows when the row is hovered or focused */
function DesktopPayeeRow({ payee: p, category, choices, onPick, onRemove }: RowProps) {
  const [open, setOpen] = useState(false)
  const group = (kind: Category['kind'], label: string) => (
    <>
      <span className="px-2.5 pt-2.5 pb-1 text-caption font-semibold text-text-secondary">{label}</span>
      {choices
        .filter((c) => c.kind === kind && !c.archived)
        .map((c) => (
          <MenuOption
            key={c.id}
            label={c.name}
            icon={iconOf(c)}
            iconKind={kind === 'Income' ? 'income' : 'expense'}
            selected={c.id === p.defaultCategoryId}
            onSelect={() => {
              setOpen(false)
              onPick(p, c)
            }}
          />
        ))}
    </>
  )

  return (
    <div className="group grid min-h-13 grid-cols-[minmax(0,1fr)_minmax(0,1.4fr)_220px_64px] items-center gap-x-4 border-t border-divider py-1">
      <span className="truncate text-body font-medium">{p.name}</span>
      <span className="flex flex-wrap gap-1">
        {p.bankNames.map((b) => (
          <span key={b} className={BANK_NAME_CHIP}>
            {b}
          </span>
        ))}
      </span>
      <span className="relative -ml-2.5">
        <CellButton open={open} onClick={() => setOpen(!open)} aria-label={`Usual category for ${p.name}`}>
          {category?.name ?? 'None'}
        </CellButton>
        {open && (
          <Popover role="listbox" label={`Usual category for ${p.name}`} align="start" width="w-60 max-h-75 overflow-y-auto" onClose={() => setOpen(false)}>
            {group('Expense', 'Spending')}
            {group('Income', 'Income')}
          </Popover>
        )}
      </span>
      <Button
        variant="danger"
        size="small"
        aria-label={`Delete ${p.name}`}
        className="justify-self-end opacity-0 group-hover:opacity-100 focus-visible:opacity-100"
        onClick={() => void onRemove(p)}
      >
        Delete
      </Button>
    </div>
  )
}

/** Phone: a row that opens the payee's sheet, or deletes with a swipe */
function PhonePayeeRow({ payee: p, category, onOpen, onRemove }: { payee: Payee; category: Category | undefined; onOpen: () => void; onRemove: Remove }) {
  return (
    <SwipeRow label={`Edit ${p.name}`} action="Delete" tone="danger" height="min-h-15" onOpen={onOpen} onSwipe={() => onRemove(p)}>
      <CategoryIcon icon={category ? iconOf(category) : 'unknown'} kind={!category ? 'unknown' : category.kind === 'Income' ? 'income' : 'expense'} />
      <span className="flex min-w-0 flex-1 flex-col gap-0.5">
        <span className="truncate text-body font-medium">{p.name}</span>
        <span className="truncate text-caption text-text-muted">{category?.name ?? 'No usual category'}</span>
      </span>
      <span aria-hidden="true" className="text-title text-chevron">
        ›
      </span>
    </SwipeRow>
  )
}

/** Phone: the payee's bank names and category circles; a tap saves and closes */
type SheetProps = { payee: Payee | null; choices: Category[]; onPick: Pick; onRemove: Remove; onClose: () => void }

function PayeeSheet({ payee: p, choices, onPick, onRemove, onClose }: SheetProps) {
  const live = (kind: Category['kind']) => choices.filter((c) => c.kind === kind && !c.archived)

  return (
    <Dialog open={p !== null} onClose={onClose} title={p?.name ?? ''} fullHeight>
      {p && (
        <div className="flex flex-col gap-4">
          {p.bankNames.length > 0 && (
            <div className="flex flex-col gap-2">
              <span className="text-label text-text-muted">Bank names it matches</span>
              <span className="flex flex-wrap gap-1.5">
                {p.bankNames.map((b) => (
                  <span key={b} className={BANK_NAME_CHIP}>
                    {b}
                  </span>
                ))}
              </span>
            </div>
          )}
          <CategoryGrid
            groups={[
              { label: 'Spending', categories: live('Expense') },
              { label: 'Income', income: true, categories: live('Income') },
            ]}
            value={p.defaultCategoryId}
            onChange={(id) => {
              const c = choices.find((x) => x.id === id)
              onClose()
              if (c) onPick(p, c)
            }}
            hint="Applies from now on"
          />
          <Button
            variant="danger"
            onClick={() => {
              onClose()
              void onRemove(p)
            }}
          >
            Delete payee
          </Button>
        </div>
      )}
    </Dialog>
  )
}
