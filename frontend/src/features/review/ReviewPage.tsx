import { useRef, useState, type ReactNode } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { shortDay } from '../../design/dates'
import { Dialog } from '../../design/Dialog'
import { EmptyCard } from '../../design/EmptyCard'
import { Icon } from '../../design/Icon'
import { LoadError } from '../../design/LoadError'
import { Money } from '../../design/Money'
import { TAG_WARNING } from '../../design/patterns'
import { Skeleton } from '../../design/Skeleton'
import { gridGroups } from '../inbox/inboxRows'
import { useAccounts, useCategories, usePayees, useToday } from '../ledger/useLedger'
import { CategoryGrid } from '../quick-add/CategoryGrid'
import { describe, type RowNames } from '../transactions/rowText'
import { useTransactionEdits, type EntryChange } from '../transactions/useTransactionEdits'
import type { ReviewStatus, Transaction } from '../transactions/useTransactions'
import { NameSheet } from './NameSheet'
import { SwipeCard } from './SwipeCard'
import { useNoteworthy, useUnreviewed, type NoteworthyReason } from './useReview'

const REASONS: Record<NoteworthyReason, string> = {
  NoCategory: 'No category',
  Payday: 'Payday',
  Zelle: 'Zelle',
  NewPayee: 'New payee',
  LargerThanUsual: 'Larger than usual',
}

/** Phone: the noteworthy charges one card at a time, then Continue reviewing goes through every other unreviewed one, newest first */
export function ReviewPage() {
  const navigate = useNavigate()
  const everything = useSearchParams()[0].has('all')
  const today = useToday()
  const noteworthy = useNoteworthy(today)
  const rest = useUnreviewed(everything)
  const accounts = useAccounts()
  const categories = useCategories()
  const payees = usePayees()
  const edits = useTransactionEdits()
  // Cards already handled, hidden while the server catches up; Undo or a failed save brings one back
  const [handled, setHandled] = useState<string[]>([])
  // What is open over the card
  const [editing, setEditing] = useState<'name' | 'category' | null>(null)
  // Saves run one after another, however fast the cards are swiped
  const queue = useRef(Promise.resolve())

  const queries = [noteworthy, accounts, categories, payees, ...(everything ? [rest] : [])]
  const list = everything ? rest.data : noteworthy.data?.items.map((i) => i.transaction)

  let body: ReactNode
  let left: number | null = null
  if (queries.some((q) => q.isError && !q.data))
    body = <LoadError busy={queries.some((q) => q.isFetching)} onRetry={() => queries.forEach((q) => q.isError && void q.refetch())} />
  else if (!list || !noteworthy.data || !accounts.data || !categories.data || !payees.data) body = <Skeleton className="h-80 w-full rounded-xl" />
  else {
    const names: RowNames = {
      accounts: new Map(accounts.data.map((a) => [a.id, a])),
      categories: new Map(categories.data.map((c) => [c.id, c])),
      payees: new Map(payees.data.map((p) => [p.id, p])),
    }
    const reasons = new Map(noteworthy.data.items.map((i) => [i.transaction.id, i.reason]))
    const open = list.filter((t) => !handled.includes(t.id))
    const [card, next] = open
    const { unreviewed } = noteworthy.data

    const bringBack = (id: string) => setHandled((all) => all.filter((x) => x !== id))
    const handle = (id: string, save: () => Promise<boolean>) => {
      setHandled((all) => [...all, id])
      queue.current = queue.current.then(async () => {
        if (!(await save())) bringBack(id)
      })
    }
    const mark = (t: Transaction, status: ReviewStatus) =>
      handle(t.id, () => edits.review([t.id], status, `${status} ${describe(t, names).payee}`, () => bringBack(t.id)))
    // Changing a card also marks it reviewed, so the next one comes up
    const change = (t: Transaction, to: EntryChange, message: string) => {
      setEditing(null)
      if (Object.keys(to).length === 0) return mark(t, 'Reviewed')
      handle(t.id, () => edits.changeEntry(t, to, message, () => bringBack(t.id)))
    }
    const categorize = (t: Transaction, categoryId: string) =>
      change(t, categoryId === t.lines[0]?.categoryId ? {} : { categoryId }, `Changed category to ${names.categories.get(categoryId)?.name ?? ''}`)
    const face = (t: Transaction) => <Face transaction={t} names={names} today={today} reason={reasons.get(t.id)} onEdit={setEditing} />

    if (card) {
      left = everything ? unreviewed : open.length
      const current = card.lines[0]?.categoryId ?? null
      const usable = categories.data.filter((c) => (!c.archived && !c.mergedIntoId && c.role === null) || c.id === current)
      body = (
        <>
          <SwipeCard key={card.id} behind={next && face(next)} onRight={() => mark(card, 'Reviewed')} onLeft={() => mark(card, 'Skipped')}>
            {face(card)}
          </SwipeCard>
          <Dialog open={editing === 'category'} onClose={() => setEditing(null)} title={describe(card, names).payee}>
            <CategoryGrid hideLabel groups={gridGroups(usable, card.amount > 0, current)} value={current} onChange={(id) => categorize(card, id)} />
          </Dialog>
          {editing === 'name' && (
            <NameSheet
              transaction={card}
              name={describe(card, names).payee}
              payees={payees.data}
              usable={usable}
              onSave={(to, name) => change(card, to, `Saved ${name}`)}
              onClose={() => setEditing(null)}
            />
          )}
        </>
      )
    } else if (list.length > 0 || queries.some((q) => q.isFetching)) body = <Skeleton className="h-80 w-full rounded-xl" />
    else if (!everything && unreviewed > 0)
      body = (
        <EmptyCard text="No more noteworthy charges">
          <Button onClick={() => navigate('/review?all=1', { replace: true })}>Continue reviewing {unreviewed}</Button>
        </EmptyCard>
      )
    else
      body = (
        <EmptyCard text="All caught up">
          <Button onClick={() => navigate('/')}>Back to Home</Button>
        </EmptyCard>
      )
  }

  return (
    <div className="mx-auto flex w-full max-w-110 flex-col gap-3 pb-4">
      <header className="flex h-header items-center justify-between">
        <Link to="/" className="flex h-touch items-center text-body font-medium text-accent no-underline">
          ‹ Home
        </Link>
        {left !== null && <span className="text-label text-text-muted tabular-nums">{left} left</span>}
      </header>
      <h1 className="text-title font-semibold">{everything ? 'Review' : 'Noteworthy'}</h1>
      {edits.problem && (
        <p role="alert" className="text-label text-warning">
          Not saved: {edits.problem.message}
        </p>
      )}
      {body}
    </div>
  )
}

type FaceProps = { transaction: Transaction; names: RowNames; today: string; reason?: NoteworthyReason; onEdit: (what: 'name' | 'category') => void }

/** What a card says; tapping the name or the category changes it, except on a transfer, and a split keeps its categories */
function Face({ transaction: t, names, today, reason, onEdit }: FaceProps) {
  const text = describe(t, names)
  const editable = text.editable && !text.transfer
  const missing = text.category === 'Uncategorized'
  const chip = 'inline-flex min-h-touch items-center gap-1.5 rounded-full px-4 text-body font-medium '
  return (
    <>
      <span className="flex h-6 items-center">{reason && <span className={TAG_WARNING}>{REASONS[reason]}</span>}</span>
      <CategoryIcon icon={missing ? 'unknown' : text.icon} kind={missing ? 'unknown' : text.kind} />
      {editable ? (
        <button type="button" aria-label={`Edit name: ${text.payee}`} onClick={() => onEdit('name')} className="flex min-h-touch max-w-full cursor-pointer items-center gap-2 px-2">
          <span className="min-w-0 text-heading font-semibold break-words">{text.payee}</span>
          <Icon name="pencil" size={16} className="shrink-0 text-text-muted" />
        </button>
      ) : (
        <span className="max-w-full text-heading font-semibold break-words">{text.payee}</span>
      )}
      <Money amount={t.amount} signed transfer={text.neutral} className="text-hero font-semibold" />
      {editable && !text.split ? (
        <button type="button" onClick={() => onEdit('category')} className={chip + 'cursor-pointer ' + (missing ? 'bg-warning-tint text-warning' : 'bg-accent-tint text-accent-strong')}>
          {missing ? 'Choose category' : text.category}
          <Icon name="chevronDown" size={16} />
        </button>
      ) : (
        <span className={chip + 'bg-surface-subtle text-text-secondary'}>{text.category}</span>
      )}
      <span className="text-label text-text-muted">
        {shortDay(t.date, today)} · {text.account}
      </span>
      {t.bankName && <span className="max-w-full truncate font-mono text-caption text-text-muted">{t.bankName}</span>}
    </>
  )
}
