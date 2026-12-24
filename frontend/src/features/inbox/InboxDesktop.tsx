import { useEffect, useRef, useState, type ComponentProps, type ReactNode } from 'react'
import { Button } from '../../design/Button'
import { Checkbox } from '../../design/Checkbox'
import { shortDay } from '../../design/dates'
import { CellButton, CellText } from '../../design/EditableCell'
import { GroupedList } from '../../design/GroupedList'
import { Icon } from '../../design/Icon'
import { Input } from '../../design/Input'
import { Money } from '../../design/Money'
import { LIST_CARD } from '../../design/patterns'
import { Popover } from '../../design/Popover'
import { ImportDialog } from '../import/ImportDialog'
import { PayeeInput } from '../transactions/EditCells'
import { AllCaughtUp, GroupHeading, ImportButton, ItemIcon, LinkLine, NoteCard, SelectionBar, TickAll } from './InboxParts'
import type { InboxView } from './InboxPage'
import { categoryGroups, choiceFor, entryLabel, existingLabel, listValue, metaText, reasonText, sharedTargets, transferGroup, transferIcon, transferLabel } from './inboxRows'
import type { InboxDuplicate, InboxItem, InboxMerge } from './useInbox'

const ROW = 'items-center gap-x-4 border-b border-divider px-5 last:border-0'

/** Desktop: Needs you, Possible duplicates and Looks right as cards of rows; the payee and category change in place */
export function InboxDesktop({ view, problem }: { view: InboxView; problem: ReactNode }) {
  const [importing, setImporting] = useState(false)
  const empty = view.total === 0

  return (
    <div className="flex flex-col gap-4 pb-4">
      <div className="flex items-end justify-between gap-4">
        <div className="flex flex-col gap-1">
          <h1 className="text-title font-semibold">Inbox</h1>
          <span className="text-label text-text-muted">{empty ? 'Nothing to review' : `${view.total} to review`}</span>
        </div>
        <ImportButton onClick={() => setImporting(true)} />
      </div>
      {!empty && <NoteCard />}
      {problem}
      {view.needsYou.length > 0 && (
        <Section title="Needs you" count={view.needsYou.length} warn>
          {view.needsGroups.map((g) => (
            <Group
              key={g.title}
              title={g.title}
              count={g.items.length}
              tickAll={<TickAll label={g.title} items={g.items} view={view} />}
              onConfirmAll={g.canConfirm ? () => view.confirmAll(g.items) : undefined}
            >
              {g.items.map((item) => (
                <NeedsRow key={item.transactionId} item={item} view={view} />
              ))}
            </Group>
          ))}
        </Section>
      )}
      {view.merges.length + view.duplicates.length > 0 && (
        <Section title="Possible duplicates" count={view.merges.length + view.duplicates.length} warn side="May be one you already have">
          {view.merges.length > 0 && (
            <Group title="Merge with yours" count={view.merges.length}>
              {view.merges.map((item) => (
                <MergeRow key={item.transactionId} item={item} view={view} />
              ))}
            </Group>
          )}
          {view.duplicates.length > 0 && (
            <Group title="Duplicates" count={view.duplicates.length}>
              {view.duplicates.map((item) => (
                <DuplicateRow key={item.transactionId} item={item} view={view} />
              ))}
            </Group>
          )}
        </Section>
      )}
      {view.looksRight.length > 0 && (
        <Section
          title="Looks right"
          count={view.looksRight.length}
          side={
            <Button onClick={() => view.confirmAll(view.looksRight)}>
              Confirm all
            </Button>
          }
        >
          {view.rightGroups.map((g) => (
            <Group key={g.title} title={g.title} count={g.items.length} tickAll={<TickAll label={`Looks right · ${g.title}`} items={g.items} view={view} />}>
              {g.items.map((item) => (
                <LooksRightRow key={item.transactionId} item={item} view={view} />
              ))}
            </Group>
          ))}
        </Section>
      )}
      {view.ticked.length > 0 && <TickedBar view={view} />}
      {empty && <AllCaughtUp view={view} action={<ImportButton className="mt-1.5" onClick={() => setImporting(true)} />} />}
      {importing && <ImportDialog onClose={() => setImporting(false)} />}
    </div>
  )
}

type SectionProps = { title: string; count: number; warn?: boolean; side?: ReactNode; children: ReactNode }

function Section({ title, count, warn = false, side, children }: SectionProps) {
  return (
    <section aria-label={title} className={LIST_CARD}>
      <div className="flex h-13 items-center justify-between gap-4 border-b border-border px-5">
        <h2 className="text-heading font-semibold">
          {title} <span className={'ml-1 ' + (warn ? 'text-warning' : 'font-medium text-text-muted')}>{count}</span>
        </h2>
        {typeof side === 'string' ? <span className="text-caption text-text-muted">{side}</span> : side}
      </div>
      {children}
    </section>
  )
}

function Group({ children, ...heading }: ComponentProps<typeof GroupHeading> & { children: ReactNode }) {
  return (
    <div className="border-border [&+&]:border-t">
      <GroupHeading {...heading} />
      {children}
    </div>
  )
}

/** The category for every ticked row; accounts are offered when all of them move money the same way */
function TickedBar({ view }: { view: InboxView }) {
  const [open, setOpen] = useState(false)
  const [first] = view.ticked
  const moneyIn = view.ticked.every((i) => i.amount > 0)
  const others = sharedTargets(view.accounts, view.ticked)
  return (
    <SelectionBar view={view} onClear={() => view.tickAll(view.ticked, false)}>
      <span className="relative flex">
        <Button variant="secondary" aria-haspopup="listbox" aria-expanded={open} onClick={() => setOpen(!open)}>
          Choose category
          <Icon name="chevronDown" size={16} className="text-text-muted" />
        </Button>
        {open && (
          <GroupedList
            label="Category"
            groups={[...(others.length ? [transferGroup(others, first)] : []), ...categoryGroups(view.categories, moneyIn)]}
            value={null}
            align="end"
            onClose={() => setOpen(false)}
            onPick={(id) => {
              setOpen(false)
              if (id) view.chooseTicked(choiceFor(id))
            }}
          />
        )}
      </span>
    </SelectionBar>
  )
}

/** The bank's description; hovering over one that is cut off shows all of it */
function Description({ text, className = '' }: { text: string; className?: string }) {
  return (
    <span data-tooltip={text} data-tooltip-if-cut className={`truncate text-caption text-text-muted ${className}`}>
      {text}
    </span>
  )
}

/** The payee line over the bank's description, which lines up with the text in the cell above it */
function Identity({ item, view, payee }: { item: InboxItem; view: InboxView; payee: ReactNode }) {
  const category = view.categories.find((c) => c.id === item.categoryId)
  const shift = useRef(false)
  return (
    <div className="flex min-w-0 items-center gap-2.5">
      <label className="relative mr-0.5 flex cursor-pointer before:absolute before:-inset-2.5">
        <Checkbox
          checked={view.isTicked(item.transactionId)}
          onClick={(e) => {
            shift.current = e.shiftKey
          }}
          onChange={(on) => view.tick(item, on, shift.current)}
          aria-label={`Select ${item.payeeName}, ${shortDay(item.date, view.today)}`}
        />
      </label>
      <span className="relative flex">
        <ItemIcon category={category} transfer={item.transferAccountId ? transferIcon(item.amount) : undefined} size="row" selected={view.linkOf(item.transactionId)?.lead} />
      </span>
      <span className="flex max-w-75 min-w-0 flex-1 flex-col gap-0.5">
        {payee}
        <Description text={item.description} className="pl-2.5" />
      </span>
      <NoteButton item={item} view={view} />
    </div>
  )
}

/** The Transactions list's note icon, faint while there is no note; a click opens a box to type one */
function NoteButton({ item, view }: { item: InboxItem; view: InboxView }) {
  const [open, setOpen] = useState(false)
  return (
    <span className="relative flex">
      <button
        type="button"
        aria-label={item.notes ? `Note: ${item.notes}` : `Add note to ${item.payeeName}`}
        aria-haspopup="dialog"
        aria-expanded={open}
        data-tooltip={open ? undefined : item.notes || 'Add note'}
        onClick={() => setOpen(true)}
        className={
          'flex size-7 shrink-0 cursor-pointer items-center justify-center rounded-sm hover:bg-surface-hover hover:text-text ' +
          (item.notes ? 'text-text-muted' : 'text-text-faint')
        }
      >
        <Icon name="note" size={16} />
      </button>
      {open && (
        <NoteBox
          initial={item.notes ?? ''}
          onDone={(notes) => {
            setOpen(false)
            if (notes !== null) view.annotate(item, notes)
          }}
        />
      )}
    </span>
  )
}

/** Enter or a click outside keeps what was typed, Esc drops it */
function NoteBox({ initial, onDone }: { initial: string; onDone: (notes: string | null) => void }) {
  const [text, setText] = useState(initial)
  const box = useRef<HTMLSpanElement>(null)
  useEffect(() => {
    box.current?.querySelector('input')?.focus()
  }, [])
  return (
    <Popover
      role="dialog"
      label="Note"
      align="start"
      width="w-80"
      takeFocus={false}
      onClose={() => onDone(text.trim())}
      onKeyDown={(e) => {
        if (e.key === 'Enter' || e.key === 'Tab') onDone(text.trim())
        else if (e.key === 'Escape') onDone(null)
        else return
        e.preventDefault()
        e.stopPropagation()
      }}
    >
      <span ref={box} className="flex">
        <Input aria-label="Note" value={text} onChange={(e) => setText(e.target.value)} maxLength={500} placeholder="Add a note" />
      </span>
    </Popover>
  )
}

/** A transfer is grey but keeps its sign, since the row belongs to one account */
function Amount({ amount, transfer = false }: { amount: number; transfer?: boolean }) {
  return (
    <span className="text-right font-semibold">
      <Money amount={amount} signed transfer={transfer} />
    </span>
  )
}

/** The payee's name as a cell: a click turns it into the Transactions list's payee box, with your payees as suggestions */
function PayeeNameCell({ item, view }: { item: InboxItem; view: InboxView }) {
  const [editing, setEditing] = useState(false)
  const link = view.linkOf(item.transactionId)
  if (!editing)
    return (
      <CellButton aria-label={`Payee: ${item.payeeName}`} onClick={() => setEditing(true)} className="font-medium">
        {item.payeeName}
      </CellButton>
    )
  return (
    <PayeeInput
      initial={item.payeeName}
      payees={view.payees}
      onDone={(payee) => {
        setEditing(false)
        if (payee) view.rename(item, payee.name, link?.lead || link?.follows ? view.matesOf(item) : [])
      }}
    />
  )
}

/** The list of accounts and categories under its trigger; picking one changes the item, and Confirm saves it */
type MenuProps = {
  item: InboxItem
  view: InboxView
  /** Needs you's button sits at the right edge of the page, so its list opens leftwards */
  align?: 'start' | 'end'
  children: (menu: { open: boolean; toggle: () => void }) => ReactNode
}

function CategoryMenu({ item, view, align = 'start', children }: MenuProps) {
  const [open, setOpen] = useState(false)
  return (
    <span className="relative flex min-w-0">
      {children({ open, toggle: () => setOpen(!open) })}
      {open && (
        <GroupedList
          label="Category"
          groups={[transferGroup(view.accounts, item), ...categoryGroups(view.categories, item.amount > 0)]}
          value={listValue(item)}
          align={align}
          onClose={() => setOpen(false)}
          onPick={(id) => {
            setOpen(false)
            // A row following another chooses for itself alone
            if (id) view.choose(item, choiceFor(id), view.linkOf(item.transactionId)?.lead ? view.matesOf(item) : [])
          }}
        />
      )}
    </span>
  )
}

/** A row waiting for a category; the first of a payee chooses for the rows linked to it, until you leave them out */
function NeedsRow({ item, view }: { item: InboxItem; view: InboxView }) {
  const category = view.categories.find((c) => c.id === item.categoryId)
  const transfer = item.transferAccountId ? transferLabel(item.amount, view.accountName(item.transferAccountId)) : null
  const shown = transfer ?? category?.name
  const link = view.linkOf(item.transactionId)
  const mates = link?.lead ? view.matesOf(item) : []
  return (
    <div className={`relative grid min-h-16 grid-cols-inbox-needs py-2 ${ROW}`}>
      {link && <LinkLine up={link.up} down={link.down} />}
      <Identity item={item} view={view} payee={<PayeeNameCell item={item} view={view} />} />
      <span className="truncate text-label text-text-muted">{metaText(item.date, item.accountName, view.today)}</span>
      <Amount amount={item.amount} transfer={!!transfer} />
      <div className="flex items-center justify-end gap-2">
        {!(link?.follows && !shown) && (
          <CategoryMenu item={item} view={view} align="end">
            {(menu) =>
              link?.follows ? (
                <CellButton open={menu.open} align="end" aria-haspopup="listbox" aria-expanded={menu.open} aria-label={`Category: ${shown}`} onClick={menu.toggle}>
                  {shown}
                </CellButton>
              ) : transfer ? (
                <Button variant="secondary" className="min-w-0" aria-haspopup="listbox" aria-expanded={menu.open} aria-label={`Transfer: ${transfer}`} onClick={menu.toggle}>
                  <Icon name={transferIcon(item.amount)} size={16} className="text-text-muted" />
                  <span className="max-w-40 truncate">{transfer}</span>
                  <Icon name="chevronDown" size={16} className="text-text-muted" />
                </Button>
              ) : category ? (
                <Button variant="secondary" className="min-w-0" aria-haspopup="listbox" aria-expanded={menu.open} aria-label={`Category: ${category.name}`} onClick={menu.toggle}>
                  <span className="max-w-40 truncate">{category.name}</span>
                  <Icon name="chevronDown" size={16} className="text-text-muted" />
                </Button>
              ) : (
                <Button variant="attention" aria-haspopup="listbox" aria-expanded={menu.open} onClick={menu.toggle}>
                  Choose category
                </Button>
              )
            }
          </CategoryMenu>
        )}
        {link?.follows ? (
          <Button
            variant="quiet"
            className="min-w-26 shrink-0"
            aria-label={`Leave out ${item.payeeName}, ${shortDay(item.date, view.today)}`}
            onClick={() => view.leaveOut(item.transactionId)}
          >
            Leave out
          </Button>
        ) : (
          (category || transfer) && (
            <Button className="min-w-26 shrink-0" onClick={() => view.confirm(item, null, mates)}>
              {mates.length ? `Confirm ${mates.length + 1}` : 'Confirm'}
            </Button>
          )
        )}
      </div>
    </div>
  )
}

function LooksRightRow({ item, view }: { item: InboxItem; view: InboxView }) {
  const category = view.categories.find((c) => c.id === item.categoryId)
  const transfer = item.transferAccountId ? transferLabel(item.amount, view.accountName(item.transferAccountId)) : null
  const shown = transfer ?? category?.name
  return (
    <div className={`grid min-h-16 grid-cols-inbox-looks-right py-2 ${ROW}`}>
      <Identity item={item} view={view} payee={<CellText className="font-medium">{item.payeeName}</CellText>} />
      <span className="truncate text-label text-text-muted">{metaText(item.date, item.accountName, view.today)}</span>
      <Amount amount={item.amount} transfer={!!transfer} />
      <div className="flex min-w-0 flex-col gap-px">
        <CategoryMenu item={item} view={view}>
          {(menu) => (
            <CellButton open={menu.open} aria-haspopup="listbox" aria-expanded={menu.open} aria-label={`Category: ${shown ?? ''}`} onClick={menu.toggle}>
              {shown}
            </CellButton>
          )}
        </CategoryMenu>
        <span className="truncate pl-2.5 text-caption text-text-muted">{reasonText(item, category?.name)}</span>
      </div>
      <div className="flex justify-end">
        <Button variant="secondary" size="small" onClick={() => view.confirm(item, null)}>
          Confirm
        </Button>
      </div>
    </div>
  )
}

/** What the new transaction and the one you already have say, one over the other */
function DuplicateRow({ item, view }: { item: InboxDuplicate; view: InboxView }) {
  const have = item.existing
  const label = existingLabel(have)
  return (
    <div className={`grid grid-cols-inbox-needs gap-y-1.5 py-3 ${ROW}`}>
      <div className="flex min-w-0 items-center gap-4">
        <span className="w-16 shrink-0 text-micro font-semibold text-warning">New</span>
        <span className="flex min-w-0 flex-1 flex-col gap-px border-l-2 border-warning pl-2.5">
          <span className="truncate font-medium">{item.payeeName}</span>
          <Description text={item.description} />
        </span>
      </div>
      <span className="truncate text-label text-text-muted">{metaText(item.date, item.accountName, view.today)}</span>
      <Amount amount={item.amount} />
      <div className="row-span-2 flex items-center justify-end gap-2">
        <Button variant="secondary" size="small" onClick={() => view.keep(item)}>
          Keep both
        </Button>
        <Button variant="danger" size="small" onClick={() => view.remove(item)}>
          Remove new
        </Button>
      </div>
      <div className="flex min-w-0 items-center gap-4">
        <span className="w-16 shrink-0 text-micro font-semibold text-text-muted">Imported</span>
        <span className="flex min-w-0 flex-1 flex-col gap-px border-l-2 border-border-control pl-2.5">
          <span className="truncate text-text-secondary">{label}</span>
          <Description text={have.description} />
        </span>
      </div>
      <span className="truncate text-label text-text-muted">{metaText(have.date, have.accountName, view.today)}</span>
      <Amount amount={item.amount} />
    </div>
  )
}

/** A waiting import that may be one of your own entries; with several, each entry has its own Merge */
function MergeRow({ item, view }: { item: InboxMerge; view: InboxView }) {
  const [only, ...rest] = item.candidates
  const several = rest.length > 0
  return (
    <div className={`grid grid-cols-inbox-needs gap-y-1.5 py-3 ${ROW}`}>
      <div className="flex min-w-0 items-center gap-4">
        <span className="w-16 shrink-0 text-micro font-semibold text-warning">New</span>
        <span className="flex min-w-0 flex-1 flex-col gap-px border-l-2 border-warning pl-2.5">
          <span className="truncate font-medium">{item.payeeName}</span>
          <Description text={item.description} />
        </span>
      </div>
      <span className="truncate text-label text-text-muted">{metaText(item.date, item.accountName, view.today)}</span>
      <Amount amount={item.amount} />
      <div className={'flex items-center justify-end gap-2' + (several ? '' : ' row-span-2')}>
        <Button variant="secondary" size="small" onClick={() => view.separate(item)}>
          {several ? 'Keep separate' : 'Keep both'}
        </Button>
        {!several && (
          <Button size="small" onClick={() => view.merge(item, only)}>
            Merge
          </Button>
        )}
      </div>
      {item.candidates.map((entry) => (
        <MergeCandidate key={entry.transactionId} entry={entry} view={view} onMerge={several ? () => view.merge(item, entry) : undefined} />
      ))}
    </div>
  )
}

/** One of your entries under the new line; its own Merge shows when there are several */
function MergeCandidate({ entry, view, onMerge }: { entry: InboxMerge['candidates'][number]; view: InboxView; onMerge?: () => void }) {
  return (
    <>
      <div className="flex min-w-0 items-center gap-4">
        <span className="w-16 shrink-0 text-micro font-semibold text-text-muted">You added</span>
        <span className="flex min-w-0 flex-1 flex-col gap-px border-l-2 border-border-control pl-2.5">
          <span className="truncate text-text-secondary">{entryLabel(entry)}</span>
        </span>
      </div>
      <span className="truncate text-label text-text-muted">{metaText(entry.date, entry.accountName, view.today)}</span>
      <Amount amount={entry.amount} />
      {onMerge && (
        <div className="flex items-center justify-end">
          <Button size="small" onClick={onMerge}>
            Merge
          </Button>
        </div>
      )}
    </>
  )
}
