import { useState } from 'react'
import { Button } from '../../design/Button'
import { Dialog } from '../../design/Dialog'
import { SHEET_FOOTER } from '../../design/patterns'
import { gridGroups } from '../inbox/inboxRows'
import { CategoryGrid } from '../quick-add/CategoryGrid'
import { PayeeField } from '../quick-add/PayeeField'
import { payeeNamed, type Category, type Payee } from '../quick-add/useQuickAddData'
import type { EntryChange } from '../transactions/useTransactionEdits'
import type { Transaction } from '../transactions/useTransactions'

type NameSheetProps = {
  transaction: Transaction
  name: string
  payees: Payee[]
  /** The categories that can be picked, the current one included */
  usable: Category[]
  onSave: (change: EntryChange, name: string) => void
  onClose: () => void
}

/** Phone: changes who a card's charge was with, and its category in the same go; a split keeps its categories */
export function NameSheet({ transaction: t, name, payees, usable, onSave, onClose }: NameSheetProps) {
  const split = t.lines.length > 1
  const current = split ? null : (t.lines[0]?.categoryId ?? null)
  const [payee, setPayee] = useState({ name, id: t.payeeId })
  const [categoryId, setCategoryId] = useState(current)
  const typed = payee.name.trim()

  const save = () => {
    const id = payee.id ?? payeeNamed(payees, typed)?.id ?? null
    const change: EntryChange = {}
    if (id === null || id !== t.payeeId) change.payee = { id, name: typed }
    if (categoryId && categoryId !== current) change.categoryId = categoryId
    onSave(change, typed)
  }

  return (
    <Dialog open fullHeight onClose={onClose} title="Edit name">
      <form
        className="flex flex-auto flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault()
          if (typed && (split || categoryId)) save()
        }}
      >
        <PayeeField
          autoFocus
          value={payee}
          onType={(next) => setPayee({ name: next, id: null })}
          onPick={(p) => {
            setPayee({ name: p.name, id: p.id })
            // An existing payee brings its usual category, which can still be changed
            const usual = usable.find((c) => c.id === p.defaultCategoryId && !c.archived)
            if (usual) setCategoryId(usual.id)
          }}
          payees={payees}
          frequent={[]}
          categoryName={(id) => usable.find((c) => c.id === id)?.name}
          desktop={false}
        />
        {!split && <CategoryGrid groups={gridGroups(usable, t.amount > 0, categoryId)} value={categoryId} onChange={setCategoryId} />}
        <div className={SHEET_FOOTER}>
          <Button type="submit" size="large" disabled={!typed || (!split && !categoryId)}>
            Save
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
