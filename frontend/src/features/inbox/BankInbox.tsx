import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { api } from '../../app/apiClient'
import { Button } from '../../design/Button'
import { shortDay } from '../../design/dates'
import { Money } from '../../design/Money'
import { LIST_CARD } from '../../design/patterns'
import { useToast } from '../../design/useToast'
import { checked } from '../ledger/apiResult'
import { useToday } from '../ledger/useLedger'
import { useBankInbox } from './useBankInbox'

const ROW = 'flex min-h-15 flex-wrap items-center justify-end gap-x-3 gap-y-1 border-b border-divider px-3.5 py-2 last:border-0'

/** Below the Inbox: what a connected bank still has pending, and what it took back or changed after you confirmed it */
export function BankInbox() {
  const queryClient = useQueryClient()
  const toast = useToast()
  const today = useToday()
  const bank = useBankInbox()
  const [problem, setProblem] = useState<string | null>(null)

  const act = async (save: () => Promise<void>) => {
    setProblem(null)
    try {
      await save()
    } catch (error) {
      setProblem((error as Error).message)
    }
    await queryClient.invalidateQueries()
  }
  const keep = (transactionId: string) =>
    act(async () => {
      checked(await api.POST('/api/bank-connections/notices/{transactionId}/keep', { params: { path: { transactionId } } }), true)
    })
  const remove = (transactionId: string) =>
    act(async () => {
      const params = { path: { transactionId } }
      const body = checked(await api.POST('/api/bank-connections/notices/{transactionId}/delete', { params }))
      toast('Deleted', async () => {
        checked(await api.POST('/api/bank-connections/notices/{transactionId}/delete/undo', { params, body }), true)
        await queryClient.invalidateQueries()
      })
    })

  const { pending = [], notices = [] } = bank.data ?? {}
  return (
    <div className="flex flex-col gap-3 pb-4 md:gap-4">
      {problem && (
        <p role="alert" className="text-label text-warning">
          {problem}
        </p>
      )}
      {notices.length > 0 && (
        <section aria-label="Changed by your bank" className="flex flex-col gap-2">
          <h2 className="text-caption font-semibold text-text-muted">Changed by your bank</h2>
          <div className={LIST_CARD}>
            {notices.map((n) => (
              <div key={n.transactionId} className={ROW}>
                <span className="flex min-w-0 flex-1 flex-col max-md:basis-full gap-0.5">
                  <span className="truncate text-body">{n.description}</span>
                  <span className="text-caption text-warning">
                    {n.change === 'Removed' ? 'Removed by your bank' : 'Now '}
                    {n.change === 'Amount' && <Money amount={n.newAmount ?? 0} />} · {shortDay(n.date, today)} · {n.accountName}
                  </span>
                </span>
                <Money amount={n.amount} signed />
                <span className="flex gap-2">
                  <Button variant="secondary" size="small" onClick={() => void keep(n.transactionId)}>
                    Keep
                  </Button>
                  <Button variant="secondary" size="small" onClick={() => void remove(n.transactionId)}>
                    Delete
                  </Button>
                </span>
              </div>
            ))}
          </div>
        </section>
      )}
      {pending.length > 0 && (
        <section aria-label="Pending" className="flex flex-col gap-2">
          <h2 className="text-caption font-semibold text-text-muted">Pending</h2>
          <div className={LIST_CARD}>
            {pending.map((p) => (
              <div key={p.id} className={ROW + ' text-text-muted'}>
                <span className="flex min-w-0 flex-1 flex-col gap-0.5">
                  <span className="truncate text-body">{p.description}</span>
                  <span className="text-caption">
                    {shortDay(p.date, today)} · {p.accountName}
                  </span>
                </span>
                <Money amount={p.amount} />
              </div>
            ))}
          </div>
        </section>
      )}
    </div>
  )
}
