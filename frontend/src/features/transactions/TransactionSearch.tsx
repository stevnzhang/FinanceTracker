import { useEffect, useId, useRef, useState } from 'react'
import { useLocation } from 'react-router'
import { Button } from '../../design/Button'
import { Icon } from '../../design/Icon'
import { SettingsLink } from '../../app/AppShell'
import { SearchField } from '../../design/Input'
import { useSlashKey } from '../../design/useSlashKey'
import { type Filters } from './useTransactions'

type PhoneHeaderProps = {
  filters: Filters
  onSearch: (q: string) => void
  /** No transactions at all, so there is nothing to search */
  blank?: boolean
}

/** Phone: the title with Search and Settings; Search opens a box under it, kept open while it holds a search */
export function PhoneHeader({ filters, onSearch, blank = false }: PhoneHeaderProps) {
  // Search on Home opens this screen with the box ready to type in
  const asked = (useLocation().state as { search?: boolean } | null)?.search === true
  const [searching, setSearching] = useState(asked || filters.q !== '')
  const close = () => {
    onSearch('')
    setSearching(false)
  }

  return (
    <>
      <header className="flex h-header items-center justify-between">
        <h1 className="text-title font-semibold">Transactions</h1>
        <div className="flex gap-2">
          {!blank && (
            <button
              type="button"
              aria-label="Search"
              aria-expanded={searching}
              onClick={() => (searching ? close() : setSearching(true))}
              className={
                'flex size-touch cursor-pointer items-center justify-center rounded-full border ' +
                (searching ? 'border-accent bg-accent-tint text-accent-strong' : 'border-border-control bg-surface text-text-secondary')
              }
            >
              <Icon name="search" size={18} />
            </button>
          )}
          <SettingsLink />
        </div>
      </header>
      {searching && !blank && (
        <div className="flex items-center gap-1">
          <SearchBox filters={filters} onSearch={onSearch} className="flex-1" autoFocus />
          <Button variant="quiet" onClick={close}>
            Cancel
          </Button>
        </div>
      )}
    </>
  )
}

/** Search waits for a pause in typing before it asks the server; the / key jumps to it */
type SearchBoxProps = { filters: Filters; onSearch: (q: string) => void; className: string; autoFocus?: boolean }

export function SearchBox({ filters, onSearch, className, autoFocus }: SearchBoxProps) {
  const [text, setText] = useState(filters.q)
  const id = useId()
  useSlashKey(id)
  const search = useRef(onSearch)
  useEffect(() => {
    search.current = onSearch
  })
  // A search changed by something else, such as the Transactions link clearing it, replaces what's in the box
  const asked = useRef(filters.q)
  useEffect(() => {
    if (filters.q !== asked.current) setText(filters.q)
    asked.current = filters.q
  }, [filters.q])
  useEffect(() => {
    if (text === filters.q) return
    const wait = setTimeout(() => {
      asked.current = text
      search.current(text)
    }, 250)
    return () => clearTimeout(wait)
  }, [text, filters.q])

  return (
    <SearchField
      id={id}
      className={className}
      autoFocus={autoFocus}
      aria-label="Search transactions"
      aria-keyshortcuts="/"
      placeholder="Search payee, notes, amount"
      value={text}
      onChange={(e) => setText(e.target.value)}
    />
  )
}
