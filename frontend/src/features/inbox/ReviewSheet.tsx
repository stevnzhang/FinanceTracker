import { useState } from 'react'
import { Button } from '../../design/Button'
import { Checkbox } from '../../design/Checkbox'
import { shortDay } from '../../design/dates'
import { Dialog } from '../../design/Dialog'
import { Field, Input } from '../../design/Input'
import { Money } from '../../design/Money'
import { moneyText } from '../../design/moneyText'
import { SegmentedControl } from '../../design/SegmentedControl'
import { CategoryGrid } from '../quick-add/CategoryGrid'
import { PayeeField } from '../quick-add/PayeeField'
import { TransferFields } from '../quick-add/TransferFields'
import type { InboxView } from './InboxPage'
import { accountChoice, accountOption, canTake, categoryChoice, gridGroups, joinNames, metaText, renamed, transferTargets } from './inboxRows'
import type { InboxItem } from './useInbox'

// More rows than this are counted instead of listed
const LISTED = 2

type ReviewSheetProps = { item: InboxItem; view: InboxView; onClose: () => void }

/** Phone: one item in a bottom sheet laid out like Quick add; tapping a category picks it, Transfer picks the other account, and Confirm saves */
export function ReviewSheet({ item, view, onClose }: ReviewSheetProps) {
  const [payee, setPayee] = useState<{ name: string; id: string | null }>({ name: item.payeeName, id: item.payeeId })
  const [picked, setPicked] = useState<string | null>(null)
  const [pickedAccount, setPickedAccount] = useState<string | null>(null)
  const [transfer, setTransfer] = useState(item.transferAccountId !== null)
  const [note, setNote] = useState(item.notes ?? '')
  const [forAll, setForAll] = useState(!view.isAlone(item.transactionId))
  const moneyIn = item.amount > 0
  // Until a category is tapped it follows the name: a payee you have brings its usual one when the item has none
  const shown = renamed(item, payee.name, view.payees, view.categories, view.accounts)
  const categoryId = picked ?? shown.categoryId
  const accountId = pickedAccount ?? shown.transferAccountId
  const filledFrom = picked ? null : shown.reason === 'UsualForPayee' ? shown.payeeName : shown.reason === 'FromBank' ? 'your bank' : shown.reason === 'Rule' ? 'a rule' : null

  const choice = transfer ? accountId && accountChoice(accountId) : categoryId && categoryChoice(categoryId)
  const mates = view.matesOf(item).filter((m) => !choice || canTake(m, choice))
  const following = forAll ? mates : []

  // Closing keeps what was typed and picked on the row until it is confirmed
  const close = () => {
    view.annotate(item, note)
    view.rename(item, payee.name, following)
    if (choice && (transfer ? pickedAccount : picked)) view.choose(shown, choice, following)
    onClose()
  }
  const confirm = () => {
    if (!choice) return
    view.annotate(item, note)
    view.confirm({ ...shown, notes: note }, choice, following)
    onClose()
  }

  const own = view.accounts.find((a) => a.id === item.accountId)
  const options = transferTargets(view.accounts, item).map(accountOption)
  const other = options.find((o) => o.value === accountId)
  const mine = own && { ...accountOption(own), detail: 'From your bank' }
  const pick = (id: string) => setPickedAccount(id)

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
        <SegmentedControl
          label="Kind"
          options={[
            { value: 'normal', label: moneyIn ? 'Received' : 'Spent' },
            { value: 'transfer', label: 'Transfer' },
          ]}
          value={transfer ? 'transfer' : 'normal'}
          onChange={(v) => setTransfer(v === 'transfer')}
        />
        {transfer ? (
          <TransferFields
            options={options}
            from={moneyIn ? other : mine}
            to={moneyIn ? mine : other}
            onFrom={pick}
            onTo={pick}
            fixed={moneyIn ? 'to' : 'from'}
          />
        ) : (
          <>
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
              groups={gridGroups(view.categories, moneyIn, categoryId)}
              value={categoryId}
              hint={filledFrom ? `Filled from ${filledFrom}` : undefined}
              onChange={setPicked}
            />
          </>
        )}
        <Field label="Note">
          <Input value={note} onChange={(e) => setNote(e.target.value)} maxLength={500} placeholder="Optional" />
        </Field>
        {/* Pinned to the sheet's bottom edge, as Quick add's Save is, so Confirm is always in view */}
        <div className="sticky -bottom-6 -mx-5 mt-auto -mb-6 border-t border-divider bg-surface px-5 pt-3 pb-6">
          {mates.length > 0 && (
            <label className="-mt-1.5 mb-1.5 flex min-h-14 cursor-pointer items-center gap-3">
              <Checkbox checked={forAll} onChange={setForAll} />
              <span className="flex min-w-0 flex-col gap-0.5">
                <span className="text-body font-medium">Use for all {mates.length + 1} from this payee</span>
                <span className="text-caption text-text-muted">Also {alsoText(mates, view.today)}</span>
              </span>
            </label>
          )}
          <Button size="large" disabled={!choice} onClick={confirm}>
            {following.length ? `Confirm ${following.length + 1}` : 'Confirm'}
          </Button>
        </div>
      </div>
    </Dialog>
  )
}

/** "Jan 20 −$7.25 and Jan 12 −$5.75", or the first two "and 4 more" */
function alsoText(items: InboxItem[], today: string): string {
  const listed = items.slice(0, LISTED).map((i) => `${shortDay(i.date, today)} ${moneyText(i.amount, { signed: true })}`)
  return joinNames(items.length > LISTED ? [...listed, `${items.length - LISTED} more`] : listed)
}
