import { useId, useState, type KeyboardEvent } from 'react'
import { Field, Input } from '../../design/Input'
import { MENU_PANEL, MenuOption } from '../../design/Menu'
import type { Payee } from './useQuickAddData'

const MAX_MATCHES = 5

type PayeeFieldProps = {
  /** What is typed, and the payee's id once one is picked */
  value: { name: string; id: string | null }
  onType: (name: string) => void
  onPick: (payee: Payee) => void
  payees: Payee[]
  /** The most used payees, offered while the field is empty */
  frequent: Payee[]
  categoryName: (id: string | null) => string | undefined
  desktop: boolean
}

/** Type-ahead over your payees; empty, it offers your most frequent ones (a list on desktop, buttons on phone) */
export function PayeeField({ value, onType, onPick, payees, frequent, categoryName, desktop }: PayeeFieldProps) {
  const listId = useId()
  const [focused, setFocused] = useState(false)
  const [dismissed, setDismissed] = useState(false)
  const [active, setActive] = useState(-1)

  const query = value.name.trim().toLowerCase()
  const matches = query
    ? payees
        .filter((p) => !p.archived && !p.mergedIntoId && p.name.toLowerCase().includes(query))
        .sort((a, b) => Number(!a.name.toLowerCase().startsWith(query)) - Number(!b.name.toLowerCase().startsWith(query)))
        .slice(0, MAX_MATCHES)
    : frequent
  const showList = focused && !dismissed && value.id === null && (query !== '' || (desktop && matches.length > 0))
  const footer = !query
    ? 'Your most frequent payees (last 60 days)'
    : matches.length
      ? '↑↓ to choose · Enter to pick'
      : `New payee “${value.name.trim()}”: pick a category below`

  const pick = (p: Payee) => {
    onPick(p)
    setActive(-1)
  }
  const keys = (e: KeyboardEvent) => {
    if (!showList) return
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      const step = e.key === 'ArrowDown' ? 1 : -1
      setActive((i) => (matches.length ? (i + step + matches.length) % matches.length : -1))
    } else if (e.key === 'Enter' && matches[active]) pick(matches[active])
    else if (e.key === 'Escape') setDismissed(true)
    else return
    // Keeps Enter from saving and Esc from closing Quick add while the list is open
    e.preventDefault()
    e.stopPropagation()
  }

  return (
    <div className="relative flex flex-col gap-2">
      <Field label="Payee">
        <Input
          role="combobox"
          aria-expanded={showList}
          aria-controls={listId}
          aria-autocomplete="list"
          aria-activedescendant={showList && matches[active] ? `${listId}-${active}` : undefined}
          autoComplete="off"
          placeholder="Who was it?"
          value={value.name}
          onChange={(e) => {
            onType(e.target.value)
            setDismissed(false)
            setActive(e.target.value.trim() ? 0 : -1)
          }}
          onFocus={() => setFocused(true)}
          onBlur={() => setFocused(false)}
          onKeyDown={keys}
        />
      </Field>
      {showList && (
        <div id={listId} role="listbox" aria-label="Payees" className={`${MENU_PANEL} absolute inset-x-0 top-full mt-1.5`}>
          {matches.map((p, i) => (
            <MenuOption
              key={p.id}
              id={`${listId}-${i}`}
              label={p.name}
              detail={categoryName(p.defaultCategoryId)}
              active={i === active}
              onSelect={() => pick(p)}
            />
          ))}
          <span className="mt-1 border-t border-divider px-2.5 pt-2 pb-1 text-caption text-text-muted">{footer}</span>
        </div>
      )}
      {!desktop && !query && frequent.length > 0 && (
        <div className="flex flex-col gap-2">
          <span className="text-caption font-semibold text-text-muted">Frequent payees</span>
          <div className="flex flex-wrap gap-2">
            {frequent.map((p) => (
              <button
                key={p.id}
                type="button"
                onClick={() => pick(p)}
                className="h-11 cursor-pointer rounded-full border border-border-control bg-surface px-3.5 text-body"
              >
                {p.name}
              </button>
            ))}
          </div>
        </div>
      )}
    </div>
  )
}
