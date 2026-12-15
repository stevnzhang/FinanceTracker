import { createContext, useContext } from 'react'

export type Toast = { message: string; undo: () => void }

type ToastApi = {
  toast: Toast | null
  show: (message: string, undo: () => void) => void
  dismiss: () => void
  hosts: string[]
  setHosts: (update: (hosts: string[]) => string[]) => void
}

export const ToastContext = createContext<ToastApi | null>(null)

/** Shows a short message with Undo; every toast can be undone */
export function useToast() {
  return useToastApi().show
}

export function useToastApi() {
  const api = useContext(ToastContext)
  if (!api) throw new Error('ToastProvider is missing')
  return api
}
