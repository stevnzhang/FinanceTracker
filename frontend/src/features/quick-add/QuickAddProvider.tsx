import { useCallback, useEffect, useState, type ReactNode } from 'react'
import { Dialog } from '../../design/Dialog'
import { useCategories, useFrequentPayees, usePayees, useToday } from '../ledger/useLedger'
import { QuickAddForm } from './QuickAddForm'
import { QuickAddContext } from './useQuickAdd'
import { useAccountChoices } from './useQuickAddData'

/** Quick add can be opened from any screen: the phone's + button or the N key on desktop */
export function QuickAddProvider({ children }: { children: ReactNode }) {
  const [open, setOpen] = useState(false)
  const show = useCallback(() => setOpen(true), [])
  const close = useCallback(() => setOpen(false), [])

  // Loaded ahead so the form opens complete, with the cursor already in the amount
  useAccountChoices(useToday())
  useCategories()
  usePayees()
  useFrequentPayees()

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key.toLowerCase() !== 'n' || e.ctrlKey || e.metaKey || e.altKey || e.repeat) return
      const target = e.target as HTMLElement
      if (target.closest('input, textarea, select, [contenteditable="true"]') || document.querySelector('dialog[open]')) return
      e.preventDefault()
      setOpen(true)
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [])

  return (
    <QuickAddContext.Provider value={show}>
      {children}
      <Dialog open={open} onClose={close} title="Add transaction" fullHeight>
        <QuickAddForm onClose={close} />
      </Dialog>
    </QuickAddContext.Provider>
  )
}
