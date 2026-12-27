import { useId, useState, type KeyboardEvent, type ReactNode } from 'react'
import { Field, Input } from '../../design/Input'
import { MENU_PANEL, MenuOption } from '../../design/Menu'
import { FORM_ROW, FORM_ROW_LABEL } from '../../design/patterns'
import { matchPayees, type Payee } from './useQuickAddData'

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
  /** As a row of a phone edit screen: the label on the left and a box with no border until touched */
  row?: boolean
  /** The field to start in when its dialog opens */
  autoFocus?: boolean
}

/** Type-ahead over your payees; empty, it offers your most frequent ones (a list on desktop, buttons on phone) */
export function PayeeField({ value, onType, onPick, payees, frequent, categoryName, desktop, row = false, autoFocus = false }: PayeeFieldProps) {
  const listId = useId()
  const [focused, setFocused] = useState(false)
  const [dismissed, setDismissed] = useState(false)
  const [active, setActive] = useState(-1)

  const query = value.name.trim().toLowerCase()
  const matches = query ? matchPayees(payees, query) : frequent
  const showList = focused && !dismissed && value.id === null && (query !== '' || (desktop && matches.length > 0))
  const footer = !query
    ? 'Your most frequent payees (last 60 days)'
    : matches.length
      ? '↑↓ to choose · Enter to pick'
      : row
        ? `New payee “${value.name.trim()}”`
        : `New payee “${value.name.trim()}”: pick a category below`

  const pick = (p: Payee) => {
    onPick(p)
    setActive(-1)
    // A picked payee is all the field needs, so the phone keyboard goes away and Save is in sight
    if (!desktop && document.activeElement instanceof HTMLElement) document.activeElement.blur()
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
      <Wrap row={row}>
        <Input
          quiet={row}
          data-autofocus={autoFocus || undefined}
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
          onFocus={(e) => {
            setFocused(true)
            if (!desktop) cursorToEnd(e.currentTarget)
          }}
          onBlur={() => setFocused(false)}
          onKeyDown={keys}
        />
      </Wrap>
      {showList && (
        <div id={listId} role="listbox" aria-label="Payees" className={`${MENU_PANEL} absolute top-full mt-1.5 ${row ? 'inset-x-2.5' : 'inset-x-0'}`}>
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

// iPhone places the cursor by the tap just after the focus, often at the start of the word, so this waits for that; a second tap still places it anywhere
const TAP_PLACED_MS = 50

function cursorToEnd(input: HTMLInputElement) {
  setTimeout(() => {
    if (document.activeElement === input) input.setSelectionRange(input.value.length, input.value.length)
  }, TAP_PLACED_MS)
}

// Labelled above the box as a form field, or on its left as a row
function Wrap({ row, children }: { row: boolean; children: ReactNode }) {
  if (!row) return <Field label="Payee">{children}</Field>
  return (
    <label className={FORM_ROW}>
      <span className={FORM_ROW_LABEL}>Payee</span>
      {children}
    </label>
  )
}
