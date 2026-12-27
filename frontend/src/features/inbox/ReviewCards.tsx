import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { api } from '../../app/apiClient'
import { Button } from '../../design/Button'
import { shortDay } from '../../design/dates'
import { Money } from '../../design/Money'
import { useToast } from '../../design/useToast'
import { ItemIcon } from './InboxParts'
import { checked } from '../ledger/apiResult'
import { useAccounts, useCategories, usePayees, useToday } from '../ledger/useLedger'
import { EditTransaction } from '../transactions/EditTransaction'
import { useTransactionEdits } from '../transactions/useTransactionEdits'
import { useBankInbox } from './useBankInbox'

// How far a card travels before letting go acts
const PAST = 90
// Matches --duration-base: the card flies off, then the next one takes its place
const LEAVE_MS = 200
const CARD = 'flex min-h-72 flex-col items-center justify-center gap-2 rounded-xl border p-5 text-center'

/** Synced transactions that already count, one card at a time: swipe left if it looks right, right to change anything about it */
export function ReviewCards() {
  const queryClient = useQueryClient()
  const toast = useToast()
  const today = useToday()
  const categories = useCategories().data ?? []
  const accounts = useAccounts().data
  const payees = usePayees().data
  const edits = useTransactionEdits()
  const review = useBankInbox().data?.review ?? []
  const [skipped, setSkipped] = useState<string[]>([])
  // Cards already swiped away, hidden while the server catches up
  const [sent, setSent] = useState<string[]>([])
  const [leaving, setLeaving] = useState(false)
  // The charge open on the Transaction screen
  const [changing, setChanging] = useState<string | null>(null)
  const [problem, setProblem] = useState<string | null>(null)
  const [moved, setMoved] = useState(0)
  const from = useRef<number | null>(null)
  // Saves run one after another, however fast the cards are swiped
  const queue = useRef(Promise.resolve())
  const editing = useQuery({
    queryKey: ['transactions', 'one', changing],
    queryFn: async () => checked(await api.GET('/api/transactions/{id}', { params: { path: { id: changing ?? '' } } })),
    enabled: changing !== null,
  }).data

  const open = review.filter((r) => !sent.includes(r.transactionId))
  const left = open.filter((r) => !skipped.includes(r.transactionId))
  const card = left[0] ?? open[0]
  const next = left[1] ?? open.find((r) => r !== card)
  const names = accounts &&
    payees && {
      accounts: new Map(accounts.map((a) => [a.id, a])),
      categories: new Map(categories.map((c) => [c.id, c])),
      payees: new Map(payees.map((p) => [p.id, p])),
    }

  const post = async (id: string, message: string | null) => {
    const params = { path: { transactionId: id } }
    const back = () => setSent((all) => all.filter((x) => x !== id))
    try {
      checked(await api.POST('/api/bank-connections/review/{transactionId}', { params, body: { categoryId: null } }), true)
      if (message)
        toast(message, async () => {
          checked(await api.POST('/api/bank-connections/review/{transactionId}/undo', { params }), true)
          back()
          await queryClient.invalidateQueries()
        })
    } catch (error) {
      back()
      setProblem((error as Error).message)
    }
    await queryClient.invalidateQueries()
  }
  // Marks a charge looked at; after the Transaction screen there is no message, so its own Undo stays
  const save = (id: string, message: string | null) => {
    if (leaving) return
    setProblem(null)
    setLeaving(true)
    setTimeout(() => {
      setSent((all) => [...all, id])
      setLeaving(false)
      queue.current = queue.current.then(() => post(id, message))
    }, LEAVE_MS)
  }
  const looksRight = () => card && save(card.transactionId, `Reviewed ${card.payeeName}`)
  const change = () => card && setChanging(card.transactionId)
  const close = () => {
    setChanging(null)
    edits.dismiss()
    void queryClient.invalidateQueries({ queryKey: ['inbox'] })
  }
  const editor = editing && names && editing.id === changing && (
    <EditTransaction key={editing.id} transaction={editing} names={names} edits={edits} onClose={close} onSaved={() => save(editing.id, null)} />
  )
  // Deleting the last charge leaves no card, but the screen still has to close itself
  if (!card) return editor || null
  const skip = () => card && setSkipped(left.length > 1 ? [...skipped, card.transactionId] : [])

  const release = () => {
    if (from.current === null) return
    from.current = null
    setMoved(0)
    if (moved < -PAST) looksRight()
    else if (moved > PAST) change()
  }
  const dragging = moved !== 0
  const action = moved < -PAST / 3 ? 'Looks right' : moved > PAST / 3 ? 'Change' : null

  const face = (r: (typeof review)[number]) => (
    <>
      <ItemIcon category={categories.find((c) => c.id === r.categoryId)} size="list" />
      <span className="text-heading font-semibold">{r.payeeName}</span>
      <Money amount={r.amount} signed className="text-hero font-semibold" />
      <span className="rounded-full bg-accent-tint px-3 py-1 text-label font-medium">{r.categoryName}</span>
      <span className="text-caption text-text-muted">
        {shortDay(r.date, today)} · {r.accountName}
      </span>
      <span className="w-full truncate font-mono text-caption text-text-muted">{r.description}</span>
    </>
  )

  return (
    <section aria-label="To review" className="mx-auto flex w-full max-w-110 flex-col gap-3 py-3 md:pt-0">
      <h2 className="text-caption font-semibold text-text-muted">Already counted · {open.length} to check</h2>
      {problem && (
        <p role="alert" className="text-label text-warning">
          {problem}
        </p>
      )}
      <div className="relative -mx-4 overflow-x-clip px-4 pb-2">
        {/* The next card waits underneath, so it is already there as the top one leaves */}
        {next && (
          <div aria-hidden="true" className={CARD + ' absolute inset-x-8 top-4 bottom-0 overflow-hidden border-border bg-surface'}>
            {face(next)}
          </div>
        )}
        <div
          // A new element for each charge, so the next one doesn't slide back from where the last one went
          key={card.transactionId}
          className={
            CARD +
            ' relative cursor-grab touch-none shadow-lifted select-none will-change-transform ' +
            (moved < -PAST ? 'border-accent bg-accent-tint ' : moved > PAST ? 'border-warning bg-warning-tint ' : 'border-border bg-surface ') +
            (dragging ? '' : 'transition-transform duration-(--duration-base) ease-out')
          }
          style={{ transform: leaving ? 'translateX(-120%) rotate(-12deg)' : `translateX(${moved}px) rotate(${moved / 24}deg)` }}
          onPointerDown={(e) => {
            from.current = e.clientX
            e.currentTarget.setPointerCapture(e.pointerId)
          }}
          onPointerMove={(e) => from.current !== null && setMoved(e.clientX - from.current)}
          onPointerUp={release}
          onPointerCancel={() => {
            from.current = null
            setMoved(0)
          }}
        >
          {action && (
            <span className={'absolute top-4 text-heading font-semibold ' + (moved < 0 ? 'right-5 text-accent' : 'left-5 text-warning')}>{action}</span>
          )}
          {face(card)}
        </div>
      </div>
      <div className="flex justify-center gap-2">
        <Button variant="primary" className="flex-1" disabled={leaving} onClick={looksRight}>
          Looks right
        </Button>
        {open.length > 1 && (
          <Button variant="quiet" onClick={skip}>
            Skip
          </Button>
        )}
        <Button variant="secondary" className="flex-1" disabled={leaving} onClick={change}>
          Change
        </Button>
      </div>
      {editor}
    </section>
  )
}
