import { CategoryIcon } from '../../design/CategoryIcon'
import { shortDay } from '../../design/dates'
import { CellText } from '../../design/EditableCell'
import { Money } from '../../design/Money'
import { DAY_HEADER, LIST_CARD } from '../../design/patterns'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useBankInbox } from '../inbox/useBankInbox'
import { useToday } from '../ledger/useLedger'
import type { Filters } from './useTransactions'

/** What connected banks haven't posted yet, above the list it will join; in no total, and nothing to change */
export function PendingCharges({ filters: f, narrow = false }: { filters: Filters; narrow?: boolean }) {
  const desktop = useIsDesktop()
  const today = useToday()
  const q = f.q.trim().toLowerCase()
  // A pending charge has no type, category or review yet
  const pending = (useBankInbox().data?.pending ?? []).filter(
    (p) =>
      !f.type && !f.category && !f.review && (!f.month || p.date.startsWith(f.month)) && (!f.account || p.accountId === f.account) && p.description.toLowerCase().includes(q),
  )
  if (pending.length === 0) return null

  return (
    <section aria-label="Pending" className="flex flex-col md:border-b md:border-border">
      <h2 className={DAY_HEADER}>Pending, not counted yet</h2>
      <div className={LIST_CARD + ' md:rounded-none md:border-0 md:px-2 md:pb-1.5'}>
        {pending.map((p) => desktop ? (
          <div key={p.id} className={'grid h-12 items-center gap-x-1 pr-3 text-text-muted ' + (narrow ? 'grid-cols-transactions-narrow' : 'grid-cols-transactions')}>
            <span />
            <span className="flex min-w-0 items-center gap-2.5">
              <CategoryIcon icon="misc" size="row" />
              <CellText>{p.description}</CellText>
            </span>
            <CellText>{shortDay(p.date, today)}</CellText>
            {!narrow && <CellText className="text-label">{p.accountName}</CellText>}
            <CellText align="end">
              <Money amount={p.amount} signed transfer className="font-medium" />
            </CellText>
          </div>
        ) : (
          <div key={p.id} className="flex min-h-17 items-center gap-3 border-b border-divider px-3.5 py-2.5 text-text-muted last:border-0">
            <CategoryIcon icon="misc" />
            <span className="flex min-w-0 flex-1 flex-col gap-0.5">
              <span className="truncate">{p.description}</span>
              <span className="truncate text-caption">
                {shortDay(p.date, today)} · {p.accountName}
              </span>
            </span>
            <Money amount={p.amount} signed transfer className="font-medium" />
          </div>
        ))}
      </div>
    </section>
  )
}
