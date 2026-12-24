import { useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { PAGE_ID } from './apiClient'

const RETRY_MS = 5000
const HELD_MS = 1000

// A reload could move rows or close a menu under the finger, so it waits for these
const HOLDS = 'dialog[open], [role="dialog"], [role="listbox"], [data-hold-updates]'

/** Reloads what is on screen when another device saves; coming back to the page already reloads, so it only listens while visible */
export function useLiveUpdates() {
  const queryClient = useQueryClient()
  useEffect(() => {
    let source: EventSource | undefined
    let retry: number | undefined
    let held: number | undefined
    let missed = false

    const reload = () => {
      window.clearTimeout(held)
      if (document.querySelector(HOLDS)) held = window.setTimeout(reload, HELD_MS)
      else void queryClient.invalidateQueries()
    }
    const connect = () => {
      window.clearTimeout(retry)
      source?.close()
      if (document.hidden) return
      const opened = new EventSource(`/api/live?page=${PAGE_ID}`)
      source = opened
      opened.addEventListener('changed', reload)
      opened.onopen = () => {
        if (missed) reload()
        missed = false
      }
      opened.onerror = () => {
        missed = true
        // The browser reconnects by itself after a dropped connection, but gives up after an error answer
        if (opened.readyState === EventSource.CLOSED) retry = window.setTimeout(connect, RETRY_MS)
      }
    }

    connect()
    document.addEventListener('visibilitychange', connect)
    return () => {
      document.removeEventListener('visibilitychange', connect)
      window.clearTimeout(retry)
      window.clearTimeout(held)
      source?.close()
    }
  }, [queryClient])
}
