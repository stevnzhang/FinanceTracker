import { useState } from 'react'
import { useNavigate } from 'react-router'
import { Button } from '../../design/Button'
import { Icon } from '../../design/Icon'
import { SearchField } from '../../design/Input'
import { DROPDOWN_BUTTON } from '../../design/Menu'
import { Money } from '../../design/Money'
import { LIST_CARD } from '../../design/patterns'
import { Picker } from '../../design/Picker'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useToday } from '../ledger/useLedger'
import { dueLabel } from './dueLabel'
import { InactiveList } from './InactiveList'
import { ItemRow } from './ItemRow'
import { FREQUENCY_LABELS, TYPE_LABELS, useItemLooks, useRecurringActions, type Item, type Frequency, type ItemType, type Recurring } from './useRecurring'

type Sort = 'type' | 'account' | 'amount' | 'due' | 'frequency' | 'name'

const SORTS: { value: Sort; label: string }[] = [
  { value: 'type', label: 'Type' },
  { value: 'account', label: 'Account' },
  { value: 'amount', label: 'Amount' },
  { value: 'due', label: 'Due date' },
  { value: 'frequency', label: 'Frequency' },
  { value: 'name', label: 'Alphabetical' },
]

const TYPES = Object.keys(TYPE_LABELS) as ItemType[]
const FREQUENCIES = Object.keys(FREQUENCY_LABELS) as Frequency[]

/** Every active item in the chosen order, under headings by type, account or frequency, then the inactive and removed ones */
export function AllTab({ data, onOpen }: { data: Recurring; onOpen: (key: string) => void }) {
  const today = useToday()
  const desktop = useIsDesktop()
  const navigate = useNavigate()
  const looks = useItemLooks()
  const actions = useRecurringActions()
  const [q, setQ] = useState('')
  const [sort, setSort] = useState<Sort>('type')
  const sortLabel = SORTS.find((s) => s.value === sort)!.label
  const [inactive, setInactive] = useState(false)
  const [removed, setRemoved] = useState(false)
  const [error, setError] = useState('')

  const match = q.trim().toLowerCase()
  // The server sends them by name, which the other orders keep among equals
  const order: Record<Sort, (a: Item, b: Item) => number> = {
    type: (a, b) => TYPES.indexOf(a.type) - TYPES.indexOf(b.type),
    account: (a, b) => looks.accountName(a.accountId).localeCompare(looks.accountName(b.accountId)),
    amount: (a, b) => Math.abs(b.amount) - Math.abs(a.amount),
    due: (a, b) => a.nextDate.localeCompare(b.nextDate),
    frequency: (a, b) => FREQUENCIES.indexOf(a.frequency) - FREQUENCIES.indexOf(b.frequency),
    name: () => 0,
  }
  const found = data.items.filter((i) => i.name.toLowerCase().includes(match)).toSorted(order[sort])
  const shown = found.filter((i) => !i.inactive)
  const stopped = found.filter((i) => i.inactive)
  const headingOf = (i: Item) =>
    sort === 'type' ? TYPE_LABELS[i.type] : sort === 'account' ? looks.accountName(i.accountId) : sort === 'frequency' ? FREQUENCY_LABELS[i.frequency] : ''
  const headings = [...new Set(shown.map(headingOf))]
  const restore = (key: string) => actions.restore(key).catch((e: Error) => setError(e.message))

  return (
    <div className="flex flex-col gap-5">
      <div className="flex items-center gap-3 md:justify-between">
        <SearchField className="min-w-0 flex-1 md:max-w-60" aria-label="Search recurring" placeholder="Search" value={q} onChange={(e) => setQ(e.target.value)} />
        <div className="w-44 shrink-0 md:w-52">
          <Picker title="Sort by" options={SORTS} value={sort} onChange={setSort} align="end">
            {(trigger) => (
              <button type="button" aria-label={`Sort by: ${sortLabel}`} className={DROPDOWN_BUTTON} {...trigger}>
                <Icon name="sortOrder" size={16} />
                <span className="hidden text-text-muted md:inline">Sort by</span>
                <span className="min-w-0 flex-1 truncate">{sortLabel}</span>
                <span aria-hidden="true" className="text-caption text-text-faint">
                  ▾
                </span>
              </button>
            )}
          </Picker>
        </div>
      </div>
      {shown.length === 0 && <p className="px-0.5 text-label text-text-muted">{match ? 'No matches' : 'Nothing active'}</p>}
      {headings.map((heading) => {
        const list = shown.filter((i) => headingOf(i) === heading)
        return (
          <section key={heading} className="flex flex-col gap-2">
            {heading && (
              <div className="flex items-baseline justify-between gap-3 px-0.5">
                <h2 className="text-heading font-semibold">{heading}</h2>
                {sort === 'type' && (
                  <span className="text-label text-text-muted">
                    <Money amount={data.totals.find((t) => t.type === list[0].type)?.yearly ?? 0} /> a year
                  </span>
                )}
              </div>
            )}
            <div className={LIST_CARD + ' divide-y divide-divider'}>
              {list.map((i) => (
                <ItemRow
                  key={i.key}
                  item={i}
                  onOpen={onOpen}
                  detail={`${FREQUENCY_LABELS[i.frequency]} · ${dueLabel(i.nextDate, today)}`}
                />
              ))}
            </div>
          </section>
        )
      })}
      {stopped.length > 0 && (
        <section className="flex flex-col items-start gap-2">
          <Button variant="quiet" aria-expanded={desktop ? inactive : undefined} onClick={() => (desktop ? setInactive(!inactive) : navigate('/recurring?tab=inactive'))}>
            {desktop && inactive ? 'Hide' : 'Show'} {stopped.length} inactive
          </Button>
          {desktop && inactive && <InactiveList items={stopped} onOpen={onOpen} />}
        </section>
      )}
      {data.hidden.length > 0 && (
        <section className="flex flex-col items-start gap-2">
          <Button variant="quiet" aria-expanded={removed} onClick={() => setRemoved(!removed)}>
            {removed ? 'Hide' : 'Show'} removed ({data.hidden.length})
          </Button>
          {error && <span className="text-label text-warning">{error}</span>}
          {removed && (
            <div className={LIST_CARD + ' w-full divide-y divide-divider'}>
              {data.hidden.map((h) => (
                <div key={h.key} className="flex min-h-14 items-center gap-3 px-4 py-2">
                  <span className="flex min-w-0 flex-1 flex-col">
                    <span className="truncate text-body">{h.name}</span>
                    <span className="truncate text-caption text-text-muted">{looks.accountName(h.accountId)}</span>
                  </span>
                  <Button variant="secondary" size="small" onClick={() => void restore(h.key)}>
                    Restore
                  </Button>
                </div>
              ))}
            </div>
          )}
        </section>
      )}
    </div>
  )
}
