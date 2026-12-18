import { useState } from 'react'
import { Button } from '../../design/Button'
import { Dialog } from '../../design/Dialog'
import { Money } from '../../design/Money'
import { CategoryGrid } from '../quick-add/CategoryGrid'
import { PayeeField } from '../quick-add/PayeeField'
import type { InboxView } from './InboxPage'
import { gridGroups, metaText, renamed } from './inboxRows'
import type { InboxItem } from './useInbox'

type ReviewSheetProps = { item: InboxItem; view: InboxView; onClose: () => void }

/** Phone: one item in a bottom sheet laid out like Quick add; tapping a category picks it and Confirm saves */
export function ReviewSheet({ item, view, onClose }: ReviewSheetProps) {
  const [payee, setPayee] = useState<{ name: string; id: string | null }>({ name: item.payeeName, id: item.payeeId })
  const [picked, setPicked] = useState<string | null>(null)
  // Until a category is tapped it follows the name: a payee you have brings its usual one when the item has none
  const shown = renamed(item, payee.name, view.payees, view.categories)
  const categoryId = picked ?? shown.categoryId
  const filledFrom = picked ? null : shown.reason === 'UsualForPayee' ? shown.payeeName : shown.reason === 'FromBank' ? 'your bank' : null

  // Closing keeps what was typed and picked on the row until it is confirmed
  const close = () => {
    view.rename(item.transactionId, payee.name)
    if (picked) view.choose(item.transactionId, picked)
    onClose()
  }
  const confirm = () => {
    if (!categoryId) return
    view.confirm(shown, categoryId)
    onClose()
  }

  return (
    <Dialog open onClose={close} title="Review transaction">
      <div className="flex flex-col gap-4">
        <div className="flex items-start gap-3">
          <div className="flex min-w-0 flex-1 flex-col gap-1">
            <span className="text-label text-text-muted">{metaText(item.date, item.accountName, view.today)}</span>
            <span className="text-caption break-words text-text-muted">From your bank: {item.description}</span>
          </div>
          <Money amount={item.amount} signed className="text-title font-bold" />
        </div>
        <PayeeField
          value={payee}
          onType={(name) => setPayee({ name, id: null })}
          onPick={(p) => setPayee({ name: p.name, id: p.id })}
          payees={view.payees}
          frequent={[]}
          categoryName={view.categoryName}
          desktop={false}
        />
        <CategoryGrid
          groups={gridGroups(view.categories, item.amount > 0)}
          value={categoryId}
          hint={filledFrom ? `Filled from ${filledFrom}` : undefined}
          onChange={setPicked}
        />
        {/* Pinned to the sheet's bottom edge, as Quick add's Save is, so Confirm is always in view */}
        <div className="sticky -bottom-6 -mx-5 mt-auto -mb-6 border-t border-divider bg-surface px-5 pt-3 pb-6">
          <Button size="large" disabled={!categoryId} onClick={confirm}>
            Confirm
          </Button>
        </div>
      </div>
    </Dialog>
  )
}
