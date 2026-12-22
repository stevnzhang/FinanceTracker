import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { api } from '../../app/apiClient'
import { Button } from '../../design/Button'
import { addDays, changedAt, todayIn } from '../../design/dates'
import { SETTINGS_ROW } from '../../design/patterns'
import { checked } from '../ledger/apiResult'
import { useTimeZone, useToday } from '../ledger/useLedger'

const NEWEST = ['backups', 'newest'] as const

const megabytes = (bytes: number) => `${(bytes / 1_000_000).toFixed(1)} MB`

/** Downloads a file the server sends as an attachment, leaving this page as it is */
const download = (path: string) => {
  window.location.href = path
}

export function DataSection() {
  const queryClient = useQueryClient()
  const zone = useTimeZone()
  const today = useToday()
  const newest = useQuery({ queryKey: NEWEST, queryFn: async () => checked(await api.GET('/api/backups/newest')) })
  const [busy, setBusy] = useState(false)
  const [problem, setProblem] = useState<string | null>(null)

  const backUpNow = async () => {
    setBusy(true)
    setProblem(null)
    try {
      queryClient.setQueryData(NEWEST, checked(await api.POST('/api/backups')))
    } catch (error) {
      setProblem((error as Error).message)
    } finally {
      setBusy(false)
    }
  }
  const status = newest.data
  // Older than 2 days means the daily job has stopped working
  const stale = status?.createdAt != null && todayIn(zone, new Date(status.createdAt)) < addDays(today, -2)

  return (
    <>
      <div className={SETTINGS_ROW}>
        <span className="text-text-muted">Export everything</span>
        <span className="flex gap-2">
          <Button variant="secondary" size="small" aria-label="Download CSV" onClick={() => download('/api/export/csv')}>
            CSV
          </Button>
          <Button variant="secondary" size="small" aria-label="Download JSON" onClick={() => download('/api/export/json')}>
            JSON
          </Button>
        </span>
      </div>
      <div className={SETTINGS_ROW}>
        <span className="flex flex-col gap-0.5">
          <span className="text-text-muted">Last backup</span>
          {status && (
            <span className={'text-label ' + (stale || !status.createdAt ? 'text-warning' : '')}>
              {!status.on
                ? 'Backups are off'
                : status.createdAt
                  ? `${changedAt(status.createdAt, zone, today)} · ${megabytes(status.sizeBytes ?? 0)}`
                  : 'None yet'}
            </span>
          )}
          {stale && <span className="text-caption text-warning">Over 2 days old</span>}
          {problem && (
            <span role="alert" className="text-caption text-warning">
              {problem}
            </span>
          )}
        </span>
        {status?.on && (
          <Button variant="secondary" size="small" className="shrink-0" disabled={busy} onClick={() => void backUpNow()}>
            {busy ? 'Backing up…' : 'Back up now'}
          </Button>
        )}
      </div>
    </>
  )
}
