import { shortDay, todayIn } from '../../design/dates'
import { useTimeZone, useToday } from '../ledger/useLedger'
import { useBankRecord } from './useInbox'

/** What the bank said about a transaction that came from an import, or that your entry is still waiting for its bank record; nothing for any other */
export function FromYourBank({ transactionId, framed }: { transactionId: string; framed: 'panel' | 'card' }) {
  const record = useBankRecord(transactionId)
  const today = useToday()
  const timeZone = useTimeZone()
  if (!record.data) return null

  const waiting = record.data.status === 'Waiting'
  const imported = record.data.importedAt ? shortDay(todayIn(timeZone, new Date(record.data.importedAt)), today) : ''
  const heading = waiting ? 'Added by you' : 'From your bank'
  const text = (
    <section aria-label={heading} className="flex flex-col gap-1 text-label">
      <h3 className="font-semibold">{heading}</h3>
      <span className="text-text-muted">
        {waiting ? "No matching bank transaction yet. When the bank's copy arrives, it merges with this one." : `${record.data.description} · imported ${imported}`}
      </span>
    </section>
  )
  if (framed === 'panel') return <div className="border-t border-divider pt-3.5">{text}</div>
  return <div className="rounded-lg border border-border bg-surface px-4 py-3.5">{text}</div>
}
