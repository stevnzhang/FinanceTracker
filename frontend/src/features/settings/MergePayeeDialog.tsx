import { useEffect, useId, useState, type KeyboardEvent } from 'react'
import { SearchField } from '../../design/Input'
import { MenuOption } from '../../design/Menu'
import { iconOf } from '../../design/icons'
import { MergeDialog } from './MergeDialog'
import type { Category } from './useCategorySettings'
import type { Payee } from './usePayeeSettings'

type Props = {
  source: Payee
  /** Already named by a rename, so the dialog opens on the confirmation */
  target: Payee | null
  payees: Payee[]
  categoryOf: (p: Payee) => Category | undefined
  merge: (intoId: string) => Promise<void>
  onClose: () => void
}

/** Pick the payee to keep from a searchable list, then confirm what moves */
export function MergePayeeDialog({ source, target, payees, categoryOf, merge, onClose }: Props) {
  const listId = useId()
  const [query, setQuery] = useState('')
  const [active, setActive] = useState(0)
  const [intoId, setIntoId] = useState(target?.id ?? null)
  const into = payees.find((p) => p.id === intoId)
  const q = query.trim().toLowerCase()
  const shown = payees.filter((p) => p.id !== source.id && p.name.toLowerCase().includes(q))
  const usual = into && categoryOf(into)
  useEffect(() => {
    document.getElementById(`${listId}-${active}`)?.scrollIntoView({ block: 'nearest' })
  }, [listId, active])

  const keys = (e: KeyboardEvent) => {
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      const step = e.key === 'ArrowDown' ? 1 : -1
      if (shown.length > 0) setActive((i) => (i + step + shown.length) % shown.length)
    } else if (e.key === 'Enter') {
      if (shown[active]) setIntoId(shown[active].id)
    } else return
    e.preventDefault()
  }

  return (
    <MergeDialog
      source={source}
      into={into}
      pickLabel="Pick a payee"
      note={
        into &&
        `All ${source.name} transactions and bank names move to ${into.name}${usual ? `, which keeps ${usual.name} as its usual category` : ''}. This can't be undone.`
      }
      confirmFirst={target !== null}
      merge={merge}
      onClose={onClose}
    >
      <div className="flex flex-col gap-3">
        <SearchField
          role="combobox"
          aria-label="Search payees to merge into"
          aria-expanded
          aria-controls={listId}
          aria-activedescendant={shown[active] && `${listId}-${active}`}
          placeholder="Search payees"
          value={query}
          onChange={(e) => {
            setQuery(e.target.value)
            setActive(0)
          }}
          onKeyDown={keys}
        />
        <div id={listId} role="listbox" aria-label="Payees" className="flex h-75 flex-col overflow-y-auto">
          {shown.map((p, i) => {
            const category = categoryOf(p)
            return (
              <MenuOption
                key={p.id}
                id={`${listId}-${i}`}
                label={p.name}
                detail={category?.name ?? 'No usual category'}
                icon={category ? iconOf(category) : 'unknown'}
                iconKind={category?.kind === 'Income' ? 'income' : 'expense'}
                selected={p.id === intoId}
                active={i === active}
                onSelect={() => setIntoId(p.id)}
              />
            )
          })}
          {shown.length === 0 && <p className="px-3 py-4 text-body text-text-muted md:px-2.5">No payees match.</p>}
        </div>
      </div>
    </MergeDialog>
  )
}
