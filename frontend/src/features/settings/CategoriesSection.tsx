import { useState } from 'react'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { Icon } from '../../design/Icon'
import { LoadError } from '../../design/LoadError'
import { SETTINGS_ROW } from '../../design/patterns'
import { SegmentedControl } from '../../design/SegmentedControl'
import { SkeletonRow } from '../../design/Skeleton'
import { SwipeRow } from '../../design/SwipeRow'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useToast } from '../../design/useToast'
import { iconOf } from '../../design/icons'
import { useCategories } from '../ledger/useLedger'
import { CategoryTable } from './CategoryDesktopRows'
import { CategoryEditScreen } from './CategoryEditScreen'
import { MergeCategoryDialog, type Run } from './CategoryParts'
import { isManaged, usage, useCategoryActions, type Category } from './useCategorySettings'

type Kind = 'Expense' | 'Income'

export function CategoriesSection() {
  const all = useCategories()
  const actions = useCategoryActions()
  const toast = useToast()
  const desktop = useIsDesktop()
  const [problem, setProblem] = useState<string | null>(null)
  const [merging, setMerging] = useState<Category | null>(null)
  const [showArchived, setShowArchived] = useState(false)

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

  if (all.isError) return <LoadError className="py-3" busy={all.isFetching} onRetry={() => void all.refetch()} />
  if (!all.data) return <SkeletonRow />

  const managed = all.data.filter(isManaged)
  const live = (kind: Kind) => managed.filter((c) => !c.archived && c.kind === kind)
  // A merged category is gone for good, so only plain archived ones can come back
  const archived = managed.filter((c) => c.archived && c.mergedIntoId === null)
  const restore = async (c: Category) => {
    if (await run(() => actions.restore(c.id))) toast(`${c.name} restored`, () => void run(() => actions.archive(c.id)))
  }

  return (
    <>
      {problem && (
        <p role="alert" className="px-3.5 py-2 text-label text-warning md:px-0">
          {problem}
        </p>
      )}
      {desktop ? (
        <>
          <CategoryTable kind="Expense" categories={live('Expense')} run={run} onMerge={setMerging} />
          <CategoryTable kind="Income" categories={live('Income')} run={run} onMerge={setMerging} />
        </>
      ) : (
        <PhoneCategories live={live} run={run} onMerge={setMerging} />
      )}
      {archived.length > 0 && (
        <div className="flex flex-col border-t border-divider pt-2">
          <Button variant="quiet" className="self-start" onClick={() => setShowArchived(!showArchived)}>
            {showArchived ? 'Hide' : 'Show'} archived ({archived.length})
          </Button>
          {showArchived &&
            archived.map((c) => (
              <div key={c.id} className={SETTINGS_ROW}>
                <span className="flex items-center gap-3 text-text-muted">
                  <CategoryIcon icon={iconOf(c)} size="row" />
                  {c.name}
                </span>
                <Button variant="secondary" size="small" onClick={() => void restore(c)}>
                  Restore
                </Button>
              </div>
            ))}
        </div>
      )}
      {merging && (
        <MergeCategoryDialog
          source={merging}
          categories={managed}
          merge={(intoId) => actions.merge(merging.id, intoId)}
          onClose={() => setMerging(null)}
        />
      )}
    </>
  )
}

/** Archives with an Undo toast */
function useArchive(run: Run) {
  const actions = useCategoryActions()
  const toast = useToast()
  return async (c: Category) => {
    const done = await run(() => actions.archive(c.id))
    if (done) toast(`${c.name} archived`, () => void run(() => actions.restore(c.id)))
    return done
  }
}

type PhoneProps = { live: (kind: Kind) => Category[]; run: Run; onMerge: (c: Category) => void }

/** Phone: Spending or Income, each category a row that opens its own screen, or archives with a swipe */
function PhoneCategories({ live, run, onMerge }: PhoneProps) {
  const [kind, setKind] = useState<Kind>('Expense')
  const [editing, setEditing] = useState<Category | { kind: Kind } | null>(null)
  const archive = useArchive(run)

  return (
    <div className="flex flex-col">
      <div className="border-b border-divider p-3">
        <SegmentedControl
          label="Kind"
          options={[
            { value: 'Expense', label: 'Spending' },
            { value: 'Income', label: 'Income' },
          ]}
          value={kind}
          onChange={setKind}
        />
      </div>
      {live(kind).map((c) => (
        <SwipeRow key={c.id} label={`Edit ${c.name}`} action="Archive" tone="warning" height="min-h-15" onOpen={() => setEditing(c)} onSwipe={() => archive(c)}>
          <CategoryIcon icon={iconOf(c)} kind={kind === 'Income' ? 'income' : 'expense'} />
          <span className="flex min-w-0 flex-1 flex-col gap-0.5">
            <span className="truncate text-body font-medium">{c.name}</span>
            <span className="text-caption text-text-muted">
              {usage(c)}
              {c.isFixed && ' · Fixed'}
            </span>
          </span>
          <span aria-hidden="true" className="text-title text-chevron">
            ›
          </span>
        </SwipeRow>
      ))}
      <button
        type="button"
        onClick={() => setEditing({ kind })}
        className="flex h-13 w-full cursor-pointer items-center gap-2 px-4 text-body font-medium text-accent"
      >
        <Icon name="plus" size={18} />
        Add {kind === 'Expense' ? 'spending' : 'income'} category
      </button>
      {editing && (
        <CategoryEditScreen
          key={'id' in editing ? editing.id : 'new'}
          category={editing}
          run={run}
          onMerge={(c) => {
            setEditing(null)
            onMerge(c)
          }}
          onClose={() => setEditing(null)}
        />
      )}
    </div>
  )
}
