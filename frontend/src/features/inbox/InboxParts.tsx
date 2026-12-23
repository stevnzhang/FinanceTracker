import type { ReactNode } from 'react'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { shortDay } from '../../design/dates'
import { Icon } from '../../design/Icon'
import { DAY_HEADER, LIST_CARD } from '../../design/patterns'
import type { Category } from '../quick-add/useQuickAddData'
import type { InboxView } from './InboxPage'
import { iconOf } from '../../design/icons'
import { joinNames } from './inboxRows'

type ItemIconProps = { category: Category | undefined; transfer?: boolean; size: 'row' | 'list'; selected?: boolean }

/** The item's category icon in its round circle, grey transfer arrows for a transfer; a warning-tinted question mark while it has neither; solid green on the row others follow */
export function ItemIcon({ category, transfer = false, size, selected = false }: ItemIconProps) {
  if (transfer) return <CategoryIcon icon="transfer" kind="transfer" size={size} selected={selected} />
  if (!category) return <CategoryIcon icon="unknown" kind="unknown" size={size} />
  return <CategoryIcon icon={iconOf(category)} kind={category.kind === 'Income' ? 'income' : 'expense'} size={size} selected={selected} />
}

/** Joins the icons of rows that share a choice; it runs behind them, over the row dividers */
export function LinkLine({ up, down }: { up: boolean; down: boolean }) {
  return <span aria-hidden="true" className={`absolute left-8.75 w-0.5 bg-accent ${up ? '-top-px' : 'top-1/2'} ${down ? 'bottom-0' : 'bottom-1/2'}`} />
}

/** Says once what waiting means for the numbers */
export function NoteCard() {
  return (
    <div className="flex items-start gap-2.5 rounded-lg border border-border bg-surface px-3.5 py-2.5 text-label text-text-secondary md:items-center">
      <Icon name="info" size={16} className="mt-px text-text-muted md:mt-0" />
      <span>Nothing here counts on Home or in your balances until you confirm it.</span>
    </div>
  )
}

/** The heading over a group of rows inside a section; one that holds Confirm all is taller */
export function GroupHeading({ title, count, onConfirmAll }: { title: string; count: number; onConfirmAll?: () => void }) {
  return (
    <div className={DAY_HEADER + (onConfirmAll ? ' h-11.5! justify-between gap-2 pb-2! md:pb-1.5!' : '')}>
      <h3>
        {title} <span className="ml-0.5 font-medium text-text-muted">{count}</span>
      </h3>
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

/** The Inbox's import button, which opens the same dialog as Accounts */
export function ImportButton({ onClick, className }: { onClick: () => void; className?: string }) {
  return (
    <Button variant="secondary" className={className} onClick={onClick}>
      Import CSV
    </Button>
  )
}
