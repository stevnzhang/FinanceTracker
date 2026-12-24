import { useCallback, useEffect, useState, type ReactNode } from 'react'
import { Dialog } from '../../design/Dialog'
import { AddAccountDialog } from '../accounts/AddAccountDialog'
import { useCategories, useFrequentPayees, usePayees, useToday } from '../ledger/useLedger'
import { QuickAddForm } from './QuickAddForm'
import { QuickAddContext } from './useQuickAdd'
import { useAccountChoices } from './useQuickAddData'

/** Quick add can be opened from any screen: the phone's + button or the N key on desktop */
export function QuickAddProvider({ children }: { children: ReactNode }) {
  const [open, setOpen] = useState<'entry' | 'account' | null>(null)
  const close = useCallback(() => setOpen(null), [])

  // Loaded ahead so the form opens complete, with the cursor already in the amount
  const { ready, accounts } = useAccountChoices(useToday())
  useCategories()
  usePayees()
  useFrequentPayees()

  // Without an account that holds transactions there is nothing to add to, so adding one comes first
  const needsAccount = ready && !accounts.some((a) => a.trackedBy === 'Transactions')
  const show = useCallback(() => setOpen(needsAccount ? 'account' : 'entry'), [needsAccount])

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key.toLowerCase() !== 'n' || e.ctrlKey || e.metaKey || e.altKey || e.repeat) return
      const target = e.target as HTMLElement
      if (target.closest('input, textarea, select, [contenteditable="true"]') || document.querySelector('dialog[open]')) return
      e.preventDefault()
      show()
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [show])

  return (
    <QuickAddContext.Provider value={show}>
      {children}
      <Dialog open={open === 'entry'} onClose={close} title="Add transaction" fullHeight>
        <QuickAddForm onClose={close} />
      </Dialog>
      <AddAccountDialog open={open === 'account'} onClose={close} onAdded={close} />
    </QuickAddContext.Provider>
  )
}
