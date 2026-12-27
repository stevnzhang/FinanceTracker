import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { api } from '../../app/apiClient'
import { Button } from '../../design/Button'
import { changedAt } from '../../design/dates'
import { Dialog } from '../../design/Dialog'
import { Icon } from '../../design/Icon'
import { Money } from '../../design/Money'
import { SETTINGS_ROW } from '../../design/patterns'
import { Picker } from '../../design/Picker'
import { useIsDesktop } from '../../design/useIsDesktop'
import { checked } from '../ledger/apiResult'
import { useTimeZone, useToday } from '../ledger/useLedger'

const LINK_SCRIPT = 'https://cdn.plaid.com/link/v2/stable/link-initialize.js'
const NOT_SYNCED = 'none'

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

/** Opens Plaid's window; null when you close it */
const openPlaid = async (token: string) => {
  await loadPlaid()
  return new Promise<{ publicToken: string; institutionName: string } | null>((resolve) => {
    const link = window.Plaid!.create({
      token,
      onSuccess: (publicToken, metadata) => {
        link.destroy()
        resolve({ publicToken, institutionName: metadata.institution?.name ?? 'Bank' })
      },
      onExit: () => {
        link.destroy()
        resolve(null)
      },
    })
    link.open()
  })
}

/** The bank's balance, and under it whether yours agrees: what still waits, and any gap waiting doesn't explain */
function Balance({ bank, app, waiting, gap }: { bank: number; app: number; waiting: number; gap: number }) {
  return (
    <span className="flex shrink-0 flex-col items-end gap-0.5">
      <Money amount={bank} className="text-heading font-semibold" />
      {gap !== 0 && (
        <>
          <span className="text-caption text-text-muted">
            App <Money amount={app} />
          </span>
          <span className="text-caption font-medium text-warning">
            Off by <Money amount={Math.abs(gap)} />
          </span>
        </>
      )}
      {waiting !== 0 && (
        <span className="text-caption text-text-muted">
          <Money amount={waiting} signed /> to confirm
        </span>
      )}
      {gap === 0 && waiting === 0 && <span className="text-caption font-medium text-accent">Matches</span>}
    </span>
  )
}

export function BanksSection() {
  const queryClient = useQueryClient()
  const desktop = useIsDesktop()
  const zone = useTimeZone()
  const today = useToday()
  const banks = useQuery({ queryKey: ['bank-connections'], queryFn: async () => checked(await api.GET('/api/bank-connections')) })
  const [busy, setBusy] = useState(false)
  const [problem, setProblem] = useState<string | null>(null)
  const [leaving, setLeaving] = useState<{ id: string; institutionName: string } | null>(null)

  // A sync can change the Inbox, balances and reports, so everything reloads
  const run = async (save: () => Promise<void>) => {
    setBusy(true)
    setProblem(null)
    try {
      await save()
    } catch (error) {
      setProblem((error as Error).message)
    }
    await queryClient.invalidateQueries()
    setBusy(false)
  }
  const sync = async () => {
    checked(await api.POST('/api/bank-connections/sync'), true)
  }
  const connect = () =>
    run(async () => {
      const { linkToken } = checked(await api.POST('/api/bank-connections/link-token'))
      const body = await openPlaid(linkToken)
      if (body) checked(await api.POST('/api/bank-connections', { body }), true)
    })
  const reconnect = (id: string) =>
    run(async () => {
      const { linkToken } = checked(await api.POST('/api/bank-connections/{id}/link-token', { params: { path: { id } } }))
      if (await openPlaid(linkToken)) await sync()
    })
  const disconnect = (id: string) => {
    setLeaving(null)
    return run(async () => {
      checked(await api.DELETE('/api/bank-connections/{id}', { params: { path: { id } } }), true)
    })
  }
  const match = (id: string, accountId: string) =>
    run(async () => {
      const body = { accountId: accountId === NOT_SYNCED ? null : accountId }
      checked(await api.PUT('/api/bank-connections/accounts/{id}', { params: { path: { id } }, body }), true)
    })

  if (!banks.data) return null
  const { configured, connections, targets } = banks.data
  const options = [{ value: NOT_SYNCED, label: 'Not synced' }, ...targets.map((t) => ({ value: t.id, label: t.name }))]

  return (
    <>
      {connections.map((bank) => (
        <div key={bank.id} className="flex flex-col border-b border-border md:mb-3 md:rounded-lg md:border">
          <div className={SETTINGS_ROW + ' bg-surface-subtle md:rounded-t-lg md:px-3.5! md:py-2.5!'}>
            <span aria-hidden="true" className="flex shrink-0 text-accent"><Icon name="bank" size={18} /></span>
            <span className="flex min-w-0 flex-1 flex-col gap-0.5">
              <span className="truncate text-heading font-semibold">{bank.institutionName}</span>
              {bank.problem && (
                <span className="text-caption text-warning">{bank.needsSignIn ? 'Sign in again to keep syncing' : bank.problem}</span>
              )}
              {bank.lastSyncedAt && <span className="text-caption text-text-muted">Synced {changedAt(bank.lastSyncedAt, zone, today)}</span>}
            </span>
            <span className="flex shrink-0 gap-2">
              {bank.needsSignIn && desktop && (
                <Button variant="secondary" size="small" disabled={busy} onClick={() => void reconnect(bank.id)}>
                  Reconnect
                </Button>
              )}
              <Button variant="warning" size="small" disabled={busy} onClick={() => setLeaving(bank)}>
                Disconnect
              </Button>
            </span>
          </div>
          {bank.accounts.map((a) => {
            const value = a.accountId ?? NOT_SYNCED
            const target = targets.find((t) => t.id === a.accountId)?.name
            // Where it goes is said only when your account is called something else
            const note = !target ? 'Not synced' : target === a.name || target === `${a.name} ••${a.mask}` ? null : `Shows as ${target}`
            return (
              <div key={a.id} className="border-b border-divider last:border-0">
                <Picker title="Goes to" options={options} value={value} onChange={(v) => void match(a.id, v)} align="end">
                  {(trigger) => (
                    <button type="button" {...trigger} disabled={busy} className={SETTINGS_ROW + ' w-full cursor-pointer border-b-0! pl-11! text-left md:pr-3.5!'}>
                      <span className="flex min-w-0 flex-1 flex-col gap-0.5">
                        <span className="truncate">{a.mask ? `${a.name} ••${a.mask}` : a.name}</span>
                        {note && <span className="truncate text-caption text-text-muted">{note}</span>}
                      </span>
                      {a.balance && <Balance {...a.balance} />}
                      <span aria-hidden="true" className="text-title text-chevron">
                        ›
                      </span>
                    </button>
                  )}
                </Picker>
              </div>
            )
          })}
        </div>
      ))}
      <div className={SETTINGS_ROW + ' border-b-0!'}>
        <span className="flex flex-col gap-0.5">
          {configured && connections.length > 0 ? (
            <>
              <span className="font-medium">All banks</span>
              <span className="text-caption text-text-muted">Sync once a day through Plaid</span>
            </>
          ) : (
            <span className="text-text-muted">{!configured ? 'Plaid keys are not set' : desktop ? 'No bank connected' : 'Connect a bank from your PC'}</span>
          )}
          {problem && (
            <span role="alert" className="text-caption text-warning">
              {problem}
            </span>
          )}
        </span>
        {configured && (
          <span className="flex shrink-0 gap-2">
            {connections.length > 0 && (
              <Button variant="secondary" size="small" disabled={busy} onClick={() => void run(sync)}>
                {busy ? 'Working…' : 'Sync now'}
              </Button>
            )}
            {desktop && (
              <Button variant="secondary" size="small" disabled={busy} onClick={() => void connect()}>
                Connect a bank
              </Button>
            )}
          </span>
        )}
      </div>
      <Dialog open={leaving !== null} onClose={() => setLeaving(null)} title={`Disconnect ${leaving?.institutionName ?? 'bank'}?`}>
        <div className="flex flex-col gap-4">
          <p className="text-body">
            Syncing stops. Your accounts and transactions stay. Connecting it again uses up another of your 10 Plaid connections.
          </p>
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setLeaving(null)}>
              Cancel
            </Button>
            <Button variant="warning" onClick={() => leaving && void disconnect(leaving.id)}>
              Disconnect
            </Button>
          </div>
        </div>
      </Dialog>
    </>
  )
}
