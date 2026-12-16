import { createContext, useContext } from 'react'

export const QuickAddContext = createContext<(() => void) | null>(null)

/** Opens Quick add over the current screen */
export function useQuickAdd() {
  const open = useContext(QuickAddContext)
  if (!open) throw new Error('QuickAddProvider is missing')
  return open
}
