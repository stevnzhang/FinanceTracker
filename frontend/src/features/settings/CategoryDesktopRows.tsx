import { useId, useState } from 'react'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { Icon } from '../../design/Icon'
import { Checkbox } from '../../design/Checkbox'
import { CellButton, CellInput, CellText } from '../../design/EditableCell'
import { Input } from '../../design/Input'
import { MenuOption } from '../../design/Menu'
import { Money } from '../../design/Money'
import { moneyText } from '../../design/moneyText'
import { Popover } from '../../design/Popover'
import { iconOf, type IconName } from '../../design/icons'
import { useToast } from '../../design/useToast'
import { finishedAmount, typedAmount } from '../../design/amount'
import { useCurrentLimits, useSetLimit } from '../budgets/useLimits'
import { IconChoices, type Run } from './CategoryParts'
import { useCategoryActions, type Category } from './useCategorySettings'

const COLUMNS = 'grid grid-cols-[44px_minmax(0,1fr)_130px_150px_120px_40px] items-center gap-x-3'

type ListProps = { kind: 'Expense' | 'Income'; categories: Category[]; run: Run; onMerge: (c: Category) => void }

/** Desktop: one kind's categories as a table you change in place, with an Add form under it */
export function CategoryTable({ kind, categories, run, onMerge }: ListProps) {
  const [adding, setAdding] = useState(false)
  const spending = kind === 'Expense'

  return (
    <div className="flex flex-col">
      <div className={COLUMNS + ' h-9 items-end border-t border-border pb-1.5 text-caption font-semibold text-text-muted'}>
        <span className="col-span-2">{spending ? 'Spending' : 'Income'}</span>
        <span>This year</span>
        <span>{spending && 'Monthly limit'}</span>
        <span>{spending && 'Fixed cost'}</span>
      </div>
      {categories.map((c) => (
        <CategoryRow key={c.id} category={c} run={run} onMerge={() => onMerge(c)} />
      ))}
      {adding ? (
        <AddCategoryForm kind={kind} run={run} onDone={() => setAdding(false)} />
      ) : (
        <Button variant="quiet" className="mb-2 self-start" onClick={() => setAdding(true)}>
          <Icon name="plus" size={18} />
          Add {spending ? 'spending' : 'income'} category
        </Button>
      )}
    </div>
  )
}

function CategoryRow({ category: c, run, onMerge }: { category: Category; run: Run; onMerge: () => void }) {
  const actions = useCategoryActions()
  const toast = useToast()
  const [renaming, setRenaming] = useState(false)
  const [open, setOpen] = useState<'icon' | 'menu' | null>(null)
  const undo = () => void run(() => actions.update(c, {}))

  const change = async (patch: Partial<Category>, message: string) => {
    setOpen(null)
    if (await run(() => actions.update(c, patch))) toast(message, undo)
  }
  const rename = (text: string) => {
    setRenaming(false)
    const name = text.trim()
    if (name && name !== c.name) void change({ name }, `Renamed to ${name}`)
  }
  const archive = async () => {
    setOpen(null)
    if (await run(() => actions.archive(c.id))) toast(`${c.name} archived`, () => void run(() => actions.restore(c.id)))
  }

  return (
    <div className={COLUMNS + ' min-h-13.5 border-t border-divider py-1'}>
      <span className="relative">
        <button
          type="button"
          aria-label={`Change icon for ${c.name}`}
          data-tooltip="Change icon"
          onClick={() => setOpen(open === 'icon' ? null : 'icon')}
          className="flex cursor-pointer rounded-full"
        >
          <CategoryIcon icon={iconOf(c)} kind={c.kind === 'Income' ? 'income' : 'expense'} />
        </button>
        {open === 'icon' && (
          <Popover role="dialog" label={`Icon for ${c.name}`} align="start" width="w-80 p-3" onClose={() => setOpen(null)}>
            <IconChoices value={c.icon} onPick={(icon) => void change({ icon }, 'Icon changed')} />
          </Popover>
        )}
      </span>
      <span className="-ml-2.5 min-w-0">
        {renaming ? (
          <CellInput aria-label="Category name" initial={c.name} onCommit={rename} onCancel={() => setRenaming(false)} />
        ) : (
          <CellButton data-tooltip="Rename" onClick={() => setRenaming(true)} className="font-medium">
            {c.name}
          </CellButton>
        )}
      </span>
      <span className="text-label text-text-muted">{c.usedThisYear || '–'}</span>
      <span className="relative -ml-2.5 min-w-0">{c.kind === 'Expense' && <LimitCell category={c} run={run} />}</span>
      <span className="flex">
        {c.kind === 'Expense' && (
          <Checkbox
            aria-label={`${c.name} is a fixed cost`}
            checked={c.isFixed}
            onChange={(isFixed) => void change({ isFixed }, `${c.name} is now ${isFixed ? 'fixed' : 'flexible'}`)}
          />
        )}
      </span>
      <span className="relative">
        <button
          type="button"
          aria-label={`More for ${c.name}`}
          onClick={() => setOpen(open === 'menu' ? null : 'menu')}
          className="flex size-8.5 cursor-pointer items-center justify-center rounded-md text-title text-text-muted hover:bg-surface-hover"
        >
          ⋯
        </button>
        {open === 'menu' && (
          <Popover role="listbox" label={`More for ${c.name}`} align="end" width="w-44" onClose={() => setOpen(null)}>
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
            <MenuOption label={<span className="text-warning">Archive</span>} onSelect={() => void archive()} />
          </Popover>
        )}
      </span>
    </div>
  )
}

/** The category's limit, changed in place; empty removes it, and the usual is shown while typing */
function LimitCell({ category: c, run }: { category: Category; run: Run }) {
  const { limits, usualOf } = useCurrentLimits()
  const setLimit = useSetLimit()
  const toast = useToast()
  const [editing, setEditing] = useState(false)
  const hintId = useId()

  if (!limits) return <CellText>–</CellText>
  const limit = limits.get(c.id) ?? null
  const usual = usualOf(c.id, c.isFixed)
  const hint = usual !== null && usual > 0

  const commit = async (text: string) => {
    setEditing(false)
    const amount = text.trim() === '' ? null : Number(finishedAmount(typedAmount(text)))
    if (amount === limit) return
    let undo: (() => Promise<void>) | undefined
    if (await run(async () => void (undo = await setLimit(c.id, amount))))
      toast(amount === null ? `${c.name} limit removed` : `${c.name} limit set to ${moneyText(amount)}`, () => void run(() => undo!()))
  }

  if (!editing)
    return (
      <CellButton aria-label={`Monthly limit for ${c.name}`} data-tooltip="Set monthly limit" onClick={() => setEditing(true)}>
        {limit === null ? <span className="text-text-muted">–</span> : <Money amount={limit} />}
      </CellButton>
    )
  return (
    <>
      <CellInput
        aria-label={`Monthly limit for ${c.name}`}
        aria-describedby={hint ? hintId : undefined}
        inputMode="decimal"
        initial={limit?.toFixed(2) ?? ''}
        onCommit={(text) => void commit(text)}
        onCancel={() => setEditing(false)}
      />
      {hint && (
        <span id={hintId} className="absolute top-full left-0 z-10 mt-1 rounded-md border border-border bg-surface px-2.5 py-1 text-caption whitespace-nowrap text-text-muted shadow-lifted">
          Usually <Money amount={usual} /> a month
        </span>
      )}
    </>
  )
}

function AddCategoryForm({ kind, run, onDone }: { kind: 'Expense' | 'Income'; run: Run; onDone: () => void }) {
  const actions = useCategoryActions()
  const [name, setName] = useState('')
  const [icon, setIcon] = useState<IconName>(kind === 'Income' ? 'plus-circle' : 'misc')

  const add = async () => {
    if (name.trim() && (await run(() => actions.create(name.trim(), icon, kind)))) onDone()
  }

  return (
    <form
      onSubmit={(e) => {
        e.preventDefault()
        void add()
      }}
      className="my-2 flex flex-col gap-3 rounded-lg border border-accent-soft bg-accent-tint p-3.5"
    >
      <div className="flex items-center gap-2.5">
        <CategoryIcon icon={icon} selected />
        <Input aria-label="New category name" placeholder="Name, e.g. Coffee" autoFocus value={name} onChange={(e) => setName(e.target.value)} className="flex-1" />
        <Button variant="secondary" onClick={onDone}>
          Cancel
        </Button>
        <Button type="submit" disabled={!name.trim()}>
          Add
        </Button>
      </div>
      <IconChoices value={icon} onPick={setIcon} />
    </form>
  )
}
