import { createContext, useContext } from 'react'

type Undo = () => void | Promise<void>
export type Toast = { message: string; undo: Undo }

type ToastApi = {
  toast: Toast | null
  show: (message: string, undo: Undo) => void
  dismiss: () => void
  hosts: string[]
  setHosts: (update: (hosts: string[]) => string[]) => void
}

export const ToastContext = createContext<ToastApi | null>(null)

/** Shows a short message with Undo; every toast can be undone */
export function useToast() {
  return useToastApi().show
}

/** Undo stays on offer after a failure, so tapping it tries again */
export async function runUndo({ undo }: Toast, show: ToastApi['show']) {
  try {
    await undo()
  } catch (error) {
    show(`Couldn't undo: ${(error as Error).message}`, undo)
  }
}

export function useToastApi() {
  const api = useContext(ToastContext)
  if (!api) throw new Error('ToastProvider is missing')
  return api
}
