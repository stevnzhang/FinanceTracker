import { useState } from 'react'
import { CategoryIcon } from '../../design/CategoryIcon'
import { CellButton, CellInput } from '../../design/EditableCell'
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
import { useCategories, usePayees } from '../ledger/useLedger'
import { payeeNamed } from '../quick-add/useQuickAddData'
import type { Run } from './CategoryParts'
import { MergePayeeDialog } from './MergePayeeDialog'
import { PayeeEditScreen } from './PayeeEditScreen'
import { iconKind } from '../ledger/iconKind'
import type { Category } from './useCategorySettings'
import { usePayeeActions, type Payee } from './usePayeeSettings'

type Pick = (p: Payee, category: Category) => void
type Rename = (p: Payee, name: string) => void
type Remove = (p: Payee) => Promise<boolean>

export function PayeesSection() {
  const payees = usePayees()
  const categories = useCategories()
  const desktop = useIsDesktop()
  const toast = useToast()
  const actions = usePayeeActions()
  const [query, setQuery] = useState('')
  const [problem, setProblem] = useState<string | null>(null)
  const [opened, setOpened] = useState<string | null>(null)
  const [merging, setMerging] = useState<{ source: Payee; target: Payee | null } | null>(null)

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

  const choices = categories.data.filter((c) => c.role === null)
  const q = query.trim().toLowerCase()
  // Payees that stand for your own accounts are transfers, which have no category
  const managed = payees.data.filter((p) => !p.archived && p.transferAccountId === null)
  const shown = managed.filter(
    (p) => !q || p.name.toLowerCase().includes(q) || p.bankNames.some((b) => b.toLowerCase().includes(q)),
  )
  const categoryOf = (p: Payee) => choices.find((c) => c.id === p.defaultCategoryId)

  const edited = (p: Payee, message: string) => toast(message, () => void run(() => actions.update(p, {})))
  const pick: Pick = async (p, c) => {
    if (c.id === p.defaultCategoryId) return
    if (await run(() => actions.update(p, { defaultCategoryId: c.id }))) edited(p, `${p.name} → ${c.name} from now on`)
  }
  // Another payee's name means the two are one, so it asks to merge them
  const sameName = (p: Payee, name: string) => payeeNamed(managed.filter((x) => x.id !== p.id), name) ?? null
  const update = async (p: Payee, patch: Parameters<typeof actions.update>[1]) => {
    const hidden = payees.data.find((x) => x.id !== p.id && x.archived && x.name.toLowerCase() === patch.name?.toLowerCase())
    if (hidden) throw new Error(`A deleted or merged payee is already named ${hidden.name}`)
    await actions.update(p, patch)
  }
  const rename: Rename = async (p, name) => {
    const target = sameName(p, name)
    if (target) setMerging({ source: p, target })
    else if (await run(() => update(p, { name }))) edited(p, `Renamed to ${name}`)
  }
  const save = async (p: Payee, name: string, defaultCategoryId: string | null) => {
    const target = sameName(p, name)
    if (!target) await update(p, { name, defaultCategoryId })
    setOpened(null)
    if (target) setMerging({ source: p, target })
    else edited(p, `Saved ${name}`)
  }
  // Kept as archived, so past transactions still show its name
  const remove: Remove = async (p) => {
    const done = await run(() => actions.archive(p.id))
    if (done) toast(`Deleted ${p.name}`, () => void run(() => actions.restore(p.id)))
    return done
  }
  const openedPayee = managed.find((p) => p.id === opened)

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
        <div className="grid h-8 grid-cols-[minmax(0,1fr)_minmax(0,1.4fr)_220px_40px] items-end gap-x-4 border-t border-border pb-1.5 text-caption font-semibold text-text-muted">
          <span>Payee</span>
          <span>Bank names it matches</span>
          <span>Usual category</span>
        </div>
      )}
      {shown.map((p) =>
        desktop ? (
          <DesktopPayeeRow
            key={p.id}
            payee={p}
            category={categoryOf(p)}
            choices={choices}
            onPick={pick}
            onRename={rename}
            onMerge={() => setMerging({ source: p, target: null })}
            onRemove={remove}
          />
        ) : (
          <PhonePayeeRow key={p.id} payee={p} category={categoryOf(p)} onOpen={() => setOpened(p.id)} onRemove={remove} />
        ),
      )}
      {!desktop && openedPayee && (
        <PayeeEditScreen
          key={openedPayee.id}
          payee={openedPayee}
          choices={choices}
          onSave={(name, categoryId) => save(openedPayee, name, categoryId)}
          onMerge={() => {
            setOpened(null)
            setMerging({ source: openedPayee, target: null })
          }}
          onRemove={() => {
            setOpened(null)
            void remove(openedPayee)
          }}
          onClose={() => setOpened(null)}
        />
      )}
      {merging && (
        <MergePayeeDialog
          source={merging.source}
          target={merging.target}
          payees={managed}
          categoryOf={categoryOf}
          merge={(intoId) => actions.merge(merging.source.id, intoId)}
          onClose={() => setMerging(null)}
        />
      )}
      {shown.length === 0 && <p className="px-3.5 py-4 text-body text-text-muted md:px-0">No payees match.</p>}
    </div>
  )
}

type RowProps = {
  payee: Payee
  category: Category | undefined
  choices: Category[]
  onPick: Pick
  onRename: Rename
  onMerge: () => void
  onRemove: Remove
}

/** Desktop: the name and usual category change in place; ⋯ holds the rest, as on a category */
function DesktopPayeeRow({ payee: p, category, choices, onPick, onRename, onMerge, onRemove }: RowProps) {
  const [open, setOpen] = useState<'category' | 'menu' | null>(null)
  const [renaming, setRenaming] = useState(false)
  const rename = (text: string) => {
    setRenaming(false)
    const name = text.trim()
    if (name && name !== p.name) onRename(p, name)
  }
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
            iconKind={iconKind(c)}
            selected={c.id === p.defaultCategoryId}
            onSelect={() => {
              setOpen(null)
              onPick(p, c)
            }}
          />
        ))}
    </>
  )

  return (
    <div className="grid min-h-13 grid-cols-[minmax(0,1fr)_minmax(0,1.4fr)_220px_40px] items-center gap-x-4 border-t border-divider py-1">
      <span className="-ml-2.5 min-w-0">
        {renaming ? (
          <CellInput aria-label="Payee name" initial={p.name} onCommit={rename} onCancel={() => setRenaming(false)} />
        ) : (
          <CellButton data-tooltip="Rename" onClick={() => setRenaming(true)} className="font-medium">
            {p.name}
          </CellButton>
        )}
      </span>
      <span className="flex flex-wrap gap-1">
        {p.bankNames.map((b) => (
          <span key={b} className={BANK_NAME_CHIP}>
            {b}
          </span>
        ))}
      </span>
      <span className="relative -ml-2.5">
        <CellButton open={open === 'category'} onClick={() => setOpen(open === 'category' ? null : 'category')} aria-label={`Usual category for ${p.name}`}>
          {category?.name ?? 'None'}
        </CellButton>
        {open === 'category' && (
          <Popover role="listbox" label={`Usual category for ${p.name}`} align="start" width="w-60 max-h-75 overflow-y-auto" onClose={() => setOpen(null)}>
            {group('Expense', 'Spending')}
            {group('Income', 'Income')}
            {group('Transfer', 'Not spending')}
          </Popover>
        )}
      </span>
      <span className="relative">
        <button
          type="button"
          aria-label={`More for ${p.name}`}
          onClick={() => setOpen(open === 'menu' ? null : 'menu')}
          className="flex size-8.5 cursor-pointer items-center justify-center rounded-md text-title text-text-muted hover:bg-surface-hover"
        >
          ⋯
        </button>
        {open === 'menu' && (
          <Popover role="listbox" label={`More for ${p.name}`} align="end" width="w-44" onClose={() => setOpen(null)}>
            <MenuOption
              label="Rename"
              onSelect={() => {
                setOpen(null)
                setRenaming(true)
              }}
            />
            <MenuOption
              label="Merge into…"
              onSelect={() => {
                setOpen(null)
                onMerge()
              }}
            />
            <MenuOption
              label={<span className="text-danger">Delete</span>}
              onSelect={() => {
                setOpen(null)
                void onRemove(p)
              }}
            />
          </Popover>
        )}
      </span>
    </div>
  )
}

/** Phone: a row that opens the payee's edit screen, or deletes with a swipe */
function PhonePayeeRow({ payee: p, category, onOpen, onRemove }: { payee: Payee; category: Category | undefined; onOpen: () => void; onRemove: Remove }) {
  return (
    <SwipeRow label={`Edit ${p.name}`} action="Delete" tone="danger" height="min-h-15" onOpen={onOpen} onSwipe={() => onRemove(p)}>
      <CategoryIcon icon={category ? iconOf(category) : 'unknown'} kind={category ? iconKind(category) : 'unknown'} />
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
