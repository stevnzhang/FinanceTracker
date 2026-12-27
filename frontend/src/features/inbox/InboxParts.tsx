import { useState, type ReactNode } from 'react'
import { Button } from '../../design/Button'
import { Checkbox } from '../../design/Checkbox'
import { CategoryIcon } from '../../design/CategoryIcon'
import { shortDay } from '../../design/dates'
import { EmptyCard } from '../../design/EmptyCard'
import { Icon } from '../../design/Icon'
import { DAY_HEADER, LIST_CARD } from '../../design/patterns'
import { ImportDialog } from '../import/ImportDialog'
import type { Category } from '../quick-add/useQuickAddData'
import type { InboxView } from './InboxPage'
import type { InboxItem } from './useInbox'
import { iconOf, type IconName } from '../../design/icons'
import { joinNames } from './inboxRows'
import { iconKind } from '../ledger/iconKind'

type ItemIconProps = { category: Category | undefined; transfer?: IconName; size: 'row' | 'list'; selected?: boolean }

/** The item's category icon in its round circle, a grey arrow showing which way a transfer goes; a warning-tinted question mark while it has neither; solid green on the row others follow */
export function ItemIcon({ category, transfer, size, selected = false }: ItemIconProps) {
  if (transfer) return <CategoryIcon icon={transfer} kind="transfer" size={size} selected={selected} />
  if (!category) return <CategoryIcon icon="unknown" kind="unknown" size={size} />
  return <CategoryIcon icon={iconOf(category)} kind={iconKind(category)} size={size} selected={selected} />
}

/** Joins the icons of rows that share a choice; it runs behind them, over the row dividers, and left puts it under the icons' middle */
export function LinkLine({ up, down, left = 'left-16.25' }: { up: boolean; down: boolean; left?: string }) {
  return <span aria-hidden="true" className={`absolute ${left} w-0.5 bg-accent ${up ? '-top-px' : 'top-1/2'} ${down ? 'bottom-0' : 'bottom-1/2'}`} />
}

/** Ticks every row of a group, or none when they all are */
export function TickAll({ label, items, view }: { label: string; items: InboxItem[]; view: InboxView }) {
  const all = items.every((i) => view.isTicked(i.transactionId))
  return (
    <label className="relative flex cursor-pointer items-center before:absolute before:-inset-2.5">
      <Checkbox checked={all} onChange={(on) => view.tickAll(items, on)} aria-label={`Select all in ${label}`} />
    </label>
  )
}

/** Stays at the foot of the screen while rows are ticked: how many, their category and Confirm */
export function SelectionBar({ view, onClear, children }: { view: InboxView; onClear?: () => void; children: ReactNode }) {
  const ready = view.ticked.filter((i) => i.categoryId || i.transferAccountId).length
  return (
    <section
      aria-label="Selected transactions"
      className="sticky bottom-[calc(var(--spacing-tabbar)+0.5rem)] z-10 flex items-center gap-2 rounded-lg border border-border-control bg-surface py-2.5 pr-2.5 pl-4 shadow-lifted md:bottom-4 md:pr-5 md:pl-5"
    >
      <span className="flex-1 text-body font-semibold whitespace-nowrap">{view.ticked.length} selected</span>
      {onClear && (
        <Button variant="quiet" onClick={onClear}>
          Clear
        </Button>
      )}
      {children}
      <Button className="shrink-0 whitespace-nowrap" disabled={!ready} onClick={view.confirmTicked}>
        Confirm {ready || ''}
      </Button>
    </section>
  )
}

/** Says once what waiting means for the numbers */
export function NoteCard() {
  return (
    <div className="flex items-start gap-2.5 rounded-lg border border-border bg-surface px-3.5 py-2.5 text-label text-text-secondary md:items-center">
      <Icon name="info" size={16} className="mt-px text-text-muted md:mt-0" />
      <span>Spending from a connected bank already counts. Everything else counts once you confirm it.</span>
    </div>
  )
}

/** The heading over a group of rows inside a section; one that holds Confirm all is taller */
export function GroupHeading({ title, count, onConfirmAll, tickAll }: { title: string; count: number; onConfirmAll?: () => void; tickAll?: ReactNode }) {
  return (
    <div className={DAY_HEADER + (onConfirmAll ? ' h-14! items-center! justify-between gap-2 pt-2 pb-0! md:h-13!' : '')}>
      <span className="flex items-center gap-3">
        {tickAll}
        <h3>
          {title} <span className="ml-0.5 font-medium text-text-muted">{count}</span>
        </h3>
      </span>
      {onConfirmAll && (
        <Button variant="secondary" size="small" onClick={onConfirmAll}>
          Confirm all
        </Button>
      )}
    </div>
  )
}

/** The empty Inbox: a check, when the last import was and, on desktop, a way to import more */
export function AllCaughtUp({ view, action }: { view: InboxView; action?: ReactNode }) {
  const last = view.lastImport
  return (
    <div className={`${LIST_CARD} flex flex-col items-center gap-2.5 px-4 py-12 text-center md:px-5 md:py-16`}>
      <span aria-hidden="true" className="flex size-13 items-center justify-center rounded-full bg-accent-tint text-accent">
        <Icon name="check" size={22} />
      </span>
      <span className="text-heading font-semibold">All caught up</span>
      {last && (
        <span className="text-body text-text-muted">
          Last import {shortDay(last.date, view.today)} · {joinNames(last.accountNames)}
        </span>
      )}
      {action}
    </div>
  )
}

/** The Inbox before the first import; phones don't import */
export function NothingImported({ desktop }: { desktop: boolean }) {
  const [importing, setImporting] = useState(false)
  return (
    <EmptyCard text="Nothing to review yet">
      {desktop && <Button onClick={() => setImporting(true)}>Import CSV</Button>}
      {importing && <ImportDialog onClose={() => setImporting(false)} />}
    </EmptyCard>
  )
}

/** The Inbox's import button, which opens the same dialog as Accounts */
export function ImportButton({ onClick, className }: { onClick: () => void; className?: string }) {
  return (
    <Button variant="secondary" className={className} onClick={onClick}>
      Import CSV
    </Button>
  )
}
