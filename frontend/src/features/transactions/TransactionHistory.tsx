import { useQuery } from '@tanstack/react-query'
import { Fragment, useState } from 'react'
import type { components } from '../../api/schema'
import { api } from '../../app/apiClient'
import { Button } from '../../design/Button'
import { changedAt, dayHeader } from '../../design/dates'
import { LoadError } from '../../design/LoadError'
import { Money } from '../../design/Money'
import { Skeleton } from '../../design/Skeleton'
import { checked } from '../ledger/apiResult'
import { useTimeZone, useToday } from '../ledger/useLedger'
import { IGNORE_LABELS, type IgnoreLevel } from '../rules/useRules'
import type { Transaction } from './useTransactions'

type Change = components['schemas']['HistoryChange']

/** How many saves show before "Show all", and again after "Show recent only" */
const FIRST = 3

/** A transaction's saves, newest first, as the server reads them from the change log */
export function TransactionHistory({ transaction: t }: { transaction: Transaction }) {
  const today = useToday()
  const timeZone = useTimeZone()
  const [all, setAll] = useState(false)
  const history = useQuery({
    queryKey: ['transactions', 'history', t.id],
    queryFn: async () => checked(await api.GET('/api/transactions/{id}/history', { params: { path: { id: t.id } } })),
  })
  const transfer = t.transferGroupId !== null

  let body
  if (history.isError && !history.data) body = <LoadError busy={history.isFetching} onRetry={() => void history.refetch()} />
  else if (!history.data)
    body = (
      <>
        <Skeleton className="h-3.5 w-48" />
        <Skeleton className="h-3 w-24" />
      </>
    )
  else
    body = (
      <>
        {history.data.slice(0, all ? undefined : FIRST).map((entry) => (
          <li key={entry.changedAt} className="flex flex-col gap-0.5">
            {entry.changes.map((change, i) => (
              <span key={i}>
                <ChangeText change={change} transfer={transfer} today={today} />
              </span>
            ))}
            <span className="text-caption text-text-muted">{changedAt(entry.changedAt, timeZone, today)}</span>
          </li>
        ))}
        {history.data.length > FIRST && (
          <li>
            <Button variant="quiet" size="small" className="-ml-2.5" aria-expanded={all} onClick={() => setAll(!all)}>
              {all ? 'Show recent only' : `Show all ${history.data.length} changes ›`}
            </Button>
          </li>
        )}
      </>
    )

  return (
    <section aria-label="History" className="flex flex-col gap-2.5 text-label">
      <h3 className="font-semibold">History</h3>
      <ul className="flex flex-col gap-2.5">{body}</ul>
    </section>
  )
}

/** One change in words: "Category: Groceries → Restaurants", "Notes added" */
function ChangeText({ change: c, transfer, today }: { change: Change; transfer: boolean; today: string }) {
  switch (c.kind) {
    case 'Added':
    case 'Deleted':
    case 'Restored':
      return c.kind
    case 'Notes':
      return !c.from ? 'Notes added' : !c.to ? 'Notes removed' : 'Notes changed'
    case 'Ignored':
      return `Ignored: ${IGNORE_LABELS[c.from as IgnoreLevel]} → ${IGNORE_LABELS[c.to as IgnoreLevel]}`
    case 'Amount':
      return (
        <>
          Amount: <Money amount={c.fromAmount ?? 0} signed={!transfer} transfer={transfer} /> →{' '}
          <Money amount={c.toAmount ?? 0} signed={!transfer} transfer={transfer} />
        </>
      )
    case 'Split':
      return (
        <>
          Split:{' '}
          {c.lines?.map((l, i) => (
            <Fragment key={i}>
              {i > 0 && ', '}
              {l.category ?? 'Uncategorized'} <Money amount={l.amount} signed />
              {l.tags && l.tags.length > 0 && ` (${l.tags.join(', ')})`}
            </Fragment>
          ))}
        </>
      )
    case 'Date': {
      const day = (d: string | null | undefined) => (d ? dayHeader(d, today, { short: true }) : '')
      return `Date: ${day(c.from)} → ${day(c.to)}`
    }
    default:
      if (!c.to) return `${c.kind} removed`
      return c.from ? `${c.kind}: ${c.from} → ${c.to}` : `${c.kind}: ${c.to}`
  }
}
