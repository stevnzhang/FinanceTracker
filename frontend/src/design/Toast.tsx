import { useCallback, useEffect, useId, useMemo, useState, type ReactNode } from 'react'
import { runUndo, ToastContext, useToastApi, type Toast } from './useToast'

const SHOWN_FOR_MS = 6000

/** Holds the one toast on screen; a new toast replaces the current one */
export function ToastProvider({ children }: { children: ReactNode }) {
  const [toast, setToast] = useState<Toast | null>(null)
  const [hosts, setHosts] = useState<string[]>([])
  const show = useCallback((message: string, undo: Toast['undo']) => setToast({ message, undo }), [])
  const dismiss = useCallback(() => setToast(null), [])

  useEffect(() => {
    if (!toast) return
    const timer = setTimeout(() => setToast((current) => (current === toast ? null : current)), SHOWN_FOR_MS)
    return () => clearTimeout(timer)
  }, [toast])

  const value = useMemo(() => ({ toast, show, dismiss, hosts, setHosts }), [toast, show, dismiss, hosts])
  return <ToastContext.Provider value={value}>{children}</ToastContext.Provider>
}

/**
 * Where the toast appears: the most recently mounted host wins, so an open dialog shows it inside itself,
 * above its backdrop, and the page shows it once the dialog closes
 */
export function ToastHost() {
  const { toast, show, dismiss, hosts, setHosts } = useToastApi()
  const id = useId()

  useEffect(() => {
    setHosts((current) => [...current, id])
    return () => setHosts((current) => current.filter((h) => h !== id))
  }, [id, setHosts])

  const visible = toast && hosts.at(-1) === id
  return (
    <div
      role="status"
      className="pointer-events-none fixed inset-x-4 top-4 z-10 flex justify-center md:inset-x-0 md:top-auto md:bottom-8"
    >
      {visible && (
        <div className="pointer-events-auto flex w-full items-center justify-between gap-4 rounded-lg bg-toast px-4 py-3.5 text-body text-toast-text shadow-popover md:w-auto md:py-3">
          <span>{toast.message}</span>
          <button
            type="button"
            onClick={() => {
              dismiss()
              void runUndo(toast, show)
            }}
            className="cursor-pointer font-semibold text-toast-action"
          >
            Undo
          </button>
        </div>
      )}
    </div>
  )
}
