import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { api } from '../../app/apiClient'
import { Button } from '../../design/Button'
import { changedAt } from '../../design/dates'
import { SETTINGS_ROW } from '../../design/patterns'
import { checked } from '../ledger/apiResult'
import { useTimeZone, useToday } from '../ledger/useLedger'

const BANKS = ['bank-connections'] as const
const LINK_SCRIPT = 'https://cdn.plaid.com/link/v2/stable/link-initialize.js'

type Link = { open: () => void; destroy: () => void }
declare global {
  interface Window {
    Plaid?: {
      create: (options: {
        token: string
        onSuccess: (publicToken: string, metadata: { institution: { name: string } | null }) => void
        onExit: () => void
      }) => Link
    }
  }
}

// Plaid requires its window to load from its own server, so it is fetched only when a bank is being connected
const loadPlaid = () =>
  new Promise<void>((resolve, reject) => {
    if (window.Plaid) return resolve()
    const script = document.createElement('script')
    script.src = LINK_SCRIPT
    script.onload = () => resolve()
    script.onerror = () => {
      script.remove()
      reject(new Error('Could not reach Plaid.'))
    }
    document.head.append(script)
  })

export function BanksSection() {
  const queryClient = useQueryClient()
  const zone = useTimeZone()
  const today = useToday()
  const banks = useQuery({ queryKey: BANKS, queryFn: async () => checked(await api.GET('/api/bank-connections')) })
  const [busy, setBusy] = useState(false)
  const [problem, setProblem] = useState<string | null>(null)

  const connect = async () => {
    setBusy(true)
    setProblem(null)
    const failed = (error: unknown) => {
      setProblem((error as Error).message)
      setBusy(false)
    }
    try {
      const { linkToken } = checked(await api.POST('/api/bank-connections/link-token'))
      await loadPlaid()
      const link = window.Plaid!.create({
        token: linkToken,
        onSuccess: (publicToken, metadata) => {
          link.destroy()
          const body = { publicToken, institutionName: metadata.institution?.name ?? 'Bank' }
          void api
            .POST('/api/bank-connections', { body })
            .then((result) => {
              checked(result, true)
              setBusy(false)
              return queryClient.invalidateQueries({ queryKey: BANKS })
            })
            .catch(failed)
        },
        onExit: () => {
          link.destroy()
          setBusy(false)
        },
      })
      link.open()
    } catch (error) {
      failed(error)
    }
  }

  return (
    <>
      {banks.data?.connections.map((bank) => (
        <div key={bank.id} className={SETTINGS_ROW}>
          <span>{bank.institutionName}</span>
          <span className="text-label text-text-muted">{changedAt(bank.createdAt, zone, today)}</span>
        </div>
      ))}
      {banks.data && (
        <div className={SETTINGS_ROW}>
          <span className="flex flex-col gap-0.5">
            <span className="text-text-muted">{banks.data.configured ? 'Plaid' : 'Plaid keys are not set'}</span>
            {problem && (
              <span role="alert" className="text-caption text-warning">
                {problem}
              </span>
            )}
          </span>
          {banks.data.configured && (
            <Button variant="secondary" size="small" className="shrink-0" disabled={busy} onClick={() => void connect()}>
              Connect a bank
            </Button>
          )}
        </div>
      )}
    </>
  )
}
