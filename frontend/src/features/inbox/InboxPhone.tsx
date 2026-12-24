import { useState, type ComponentProps, type ReactNode } from 'react'
import { Button } from '../../design/Button'
import { Checkbox } from '../../design/Checkbox'
import { Dialog } from '../../design/Dialog'
import { MenuOption } from '../../design/Menu'
import { Money } from '../../design/Money'
import { LIST_CARD } from '../../design/patterns'
import { SegmentedControl } from '../../design/SegmentedControl'
import { SwipeRow } from '../../design/SwipeRow'
import { AllCaughtUp, GroupHeading, ItemIcon, LinkLine, NoteCard, SelectionBar, TickAll } from './InboxParts'
import { accountChoice, accountOption, type Choice, categoryChoice, entryLabel, gridGroups, existingLabel, metaText, sharedTargets, transferIcon, transferLabel } from './inboxRows'
import { CategoryGrid } from '../quick-add/CategoryGrid'
import type { InboxView } from './InboxPage'
import { ReviewSheet } from './ReviewSheet'
import type { InboxDuplicate, InboxItem, InboxMerge, YourEntry } from './useInbox'

/** Phone: the three sections as grouped cards; a row opens a sheet, and a row that looks right also confirms with a swipe */
export function InboxPhone({ view, problem }: { view: InboxView; problem: ReactNode }) {
  const [openId, setOpenId] = useState<string | null>(null)
  const [selecting, setSelecting] = useState(false)
  const [choosing, setChoosing] = useState(false)
  const empty = view.total === 0
  const open = [...view.needsYou, ...view.looksRight].find((i) => i.transactionId === openId)

  return (
    <div className="flex flex-col gap-2.5 pb-4">
      <div className="flex items-center justify-between">
        <span className="text-caption text-text-muted">{empty ? 'Nothing to review' : `${view.total} to review`}</span>
        {(selecting || view.needsYou.length + view.looksRight.length > 1) && (
          <Button
            variant="quiet"
            size="small"
            onClick={() => {
              view.tickAll(view.ticked, false)
              setSelecting(!selecting)
            }}
          >
            {selecting ? 'Done' : 'Select'}
          </Button>
        )}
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
              tickAll={selecting && <TickAll label={g.title} items={g.items} view={view} />}
              onConfirmAll={g.canConfirm ? () => view.confirmAll(g.items) : undefined}
            >
              {g.items.map((item) => (
                <PhoneRow key={item.transactionId} item={item} view={view} selecting={selecting} onOpen={() => setOpenId(item.transactionId)} />
              ))}
            </Group>
          ))}
        </Section>
      )}
      {view.merges.length + view.duplicates.length > 0 && (
        <Section title="Possible duplicates" count={view.merges.length + view.duplicates.length} warn>
          {view.merges.length > 0 && (
            <Group title="Merge with yours" count={view.merges.length}>
              {view.merges.map((item) => (
                <MergeCard key={item.transactionId} item={item} view={view} />
              ))}
            </Group>
          )}
          {view.duplicates.length > 0 && (
            <Group title="Duplicates" count={view.duplicates.length}>
              {view.duplicates.map((item) => (
                <DuplicateCard key={item.transactionId} item={item} view={view} />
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
            <Button size="small" onClick={() => view.confirmAll(view.looksRight)}>
              Confirm all
            </Button>
          }
        >
          {view.rightGroups.map((g) => (
            <Group key={g.title} title={g.title} count={g.items.length} tickAll={selecting && <TickAll label={`Looks right · ${g.title}`} items={g.items} view={view} />}>
              {g.items.map((item) => (
                <PhoneRow key={item.transactionId} item={item} view={view} selecting={selecting} swipe onOpen={() => setOpenId(item.transactionId)} />
              ))}
            </Group>
          ))}
        </Section>
      )}
      {view.ticked.length > 0 && (
        <SelectionBar view={view}>
          <Button variant="secondary" onClick={() => setChoosing(true)}>
            Category
          </Button>
        </SelectionBar>
      )}
      {choosing && <TickedSheet view={view} onClose={() => setChoosing(false)} />}
      {empty && <AllCaughtUp view={view} />}
      {open && <ReviewSheet key={open.transactionId} item={open} view={view} onClose={() => setOpenId(null)} />}
    </div>
  )
}

/** The category or transfer account for every ticked row; Transfer shows when all of them move money the same way */
function TickedSheet({ view, onClose }: { view: InboxView; onClose: () => void }) {
  const [transfer, setTransfer] = useState(false)
  const count = view.ticked.length
  const moneyIn = view.ticked.every((i) => i.amount > 0)
  const accounts = sharedTargets(view.accounts, view.ticked)
  const title = transfer ? `Transfer ${count} ${moneyIn ? 'from' : 'to'}` : `Category for ${count}`
  const pick = (choice: Choice) => {
    view.chooseTicked(choice)
    onClose()
  }
  return (
    <Dialog open onClose={onClose} title={title}>
      <div className="flex flex-col gap-4">
        {accounts.length > 0 && (
          <SegmentedControl
            label="Kind"
            options={[
              { value: 'normal', label: moneyIn ? 'Received' : 'Spent' },
              { value: 'transfer', label: 'Transfer' },
            ]}
            value={transfer ? 'transfer' : 'normal'}
            onChange={(v) => setTransfer(v === 'transfer')}
          />
        )}
        {transfer ? (
          <div role="listbox" aria-label={title} className="flex flex-col">
            {accounts.map(accountOption).map((o) => (
              <MenuOption key={o.value} {...o} onSelect={() => pick(accountChoice(o.value))} />
            ))}
          </div>
        ) : (
          <CategoryGrid hideLabel groups={gridGroups(view.categories, moneyIn)} value={null} onChange={(id) => pick(categoryChoice(id))} />
        )}
      </div>
    </Dialog>
  )
}

/** Holds groups, each with its own card */
type SectionProps = { title: string; count: number; warn?: boolean; side?: ReactNode; children: ReactNode }

function Section({ title, count, warn = false, side, children }: SectionProps) {
  return (
    <section aria-label={title} className="flex flex-col">
      <div className="flex min-h-9 items-end justify-between gap-2 px-1">
        <h2 className="text-body font-semibold">
          {title} <span className={'ml-0.5 ' + (warn ? 'text-warning' : 'font-medium text-text-muted')}>{count}</span>
        </h2>
        {side}
      </div>
      {children}
    </section>
  )
}

function Group({ children, ...heading }: ComponentProps<typeof GroupHeading> & { children: ReactNode }) {
  return (
    <div>
      <GroupHeading {...heading} />
      <div className={LIST_CARD}>{children}</div>
    </div>
  )
}

/** A two-line row like the Transactions list's: icon, payee over what is known, amount, › */
function PhoneRow({ item, view, swipe = false, selecting, onOpen }: { item: InboxItem; view: InboxView; swipe?: boolean; selecting: boolean; onOpen: () => void }) {
  const category = view.categories.find((c) => c.id === item.categoryId)
  const meta = metaText(item.date, item.accountName, view.today)
  const transfer = item.transferAccountId ? transferLabel(item.amount, view.accountName(item.transferAccountId)) : null
  const [lead, attention] = transfer ? [transfer, false] : item.newPayee ? ['New payee', true] : !category ? ['Choose a category', true] : [category.name, false]
  const label = `Review ${item.payeeName}`
  const link = view.linkOf(item.transactionId)

  const content = (
    <>
      {link && <LinkLine up={link.up} down={link.down} left={selecting ? 'left-15.75' : 'left-8.25'} />}
      <span className="relative flex">
        <ItemIcon category={category} transfer={transfer ? transferIcon(item.amount) : undefined} size="list" selected={link?.lead} />
      </span>
      <span className="flex min-w-0 flex-1 flex-col gap-0.5">
        <span className="truncate font-medium">{item.payeeName}</span>
        <span className={'truncate text-caption ' + (attention ? 'text-warning' : 'text-text-muted')}>
          {lead} · {meta}
        </span>
      </span>
      <Money amount={item.amount} signed transfer={!!transfer} className="font-semibold" />
      {!selecting && (
        <span aria-hidden="true" className="-ml-1 text-title text-chevron">
          ›
        </span>
      )}
    </>
  )
  if (selecting)
    return (
      <label className="relative flex min-h-17 w-full cursor-pointer items-center gap-3 border-b border-divider px-3.5 py-2.5 last:border-0">
        <Checkbox checked={view.isTicked(item.transactionId)} onChange={(on) => view.tick(item, on)} aria-label={`Select ${item.payeeName}`} />
        {content}
      </label>
    )
  if (swipe)
    return (
      <SwipeRow label={label} action="Confirm" tone="accent" onOpen={onOpen} onSwipe={() => view.confirm(item, null)}>
        {content}
      </SwipeRow>
    )
  return (
    <button
      type="button"
      aria-label={label}
      onClick={onOpen}
      className="relative flex min-h-17 w-full cursor-pointer items-center gap-3 border-b border-divider px-3.5 py-2.5 text-left last:border-0"
    >
      {content}
    </button>
  )
}

/** The new transaction over the one you have, with Keep both and Remove */
function DuplicateCard({ item, view }: { item: InboxDuplicate; view: InboxView }) {
  const have = item.existing
  const label = existingLabel(have)
  return (
    <div className="flex flex-col gap-2 border-b border-divider p-3 last:border-0">
      <div className="flex items-start gap-2.5">
        <span className="w-16 shrink-0 pt-0.5 text-micro font-semibold text-warning">New</span>
        <span className="flex min-w-0 flex-1 flex-col gap-0.5 border-l-2 border-warning pl-2.5">
          <span className="truncate font-medium">{item.payeeName}</span>
          <span className="text-caption text-text-muted">{metaText(item.date, item.accountName, view.today)}</span>
        </span>
        <Money amount={item.amount} signed className="font-semibold" />
      </div>
      <div className="flex items-start gap-2.5">
        <span className="w-16 shrink-0 pt-0.5 text-micro font-semibold text-text-muted">Imported</span>
        <span className="flex min-w-0 flex-1 flex-col gap-0.5 border-l-2 border-border-control pl-2.5">
          <span className="truncate text-text-secondary">{label}</span>
          <span className="text-caption text-text-muted">{metaText(have.date, have.accountName, view.today)}</span>
        </span>
        <Money amount={item.amount} signed />
      </div>
      <div className="grid grid-cols-2 gap-2 pt-1">
        <Button variant="secondary" onClick={() => view.keep(item)}>
          Keep both
        </Button>
        <Button variant="danger" onClick={() => view.remove(item)}>
          Remove new
        </Button>
      </div>
    </div>
  )
}

/** A waiting import over your entries it may be; with several you tap the one to merge into */
function MergeCard({ item, view }: { item: InboxMerge; view: InboxView }) {
  const [picked, setPicked] = useState<string | null>(null)
  const several = item.candidates.length > 1
  const entry = several ? item.candidates.find((c) => c.transactionId === picked) : item.candidates[0]
  return (
    <div className={'flex flex-col border-b border-divider p-3 last:border-0 ' + (several ? 'gap-1.5' : 'gap-2')}>
      <div className="flex items-start gap-2.5">
        <span className="w-16 shrink-0 pt-0.5 text-micro font-semibold text-warning">New</span>
        <span className="flex min-w-0 flex-1 flex-col gap-0.5 border-l-2 border-warning pl-2.5">
          <span className="truncate font-medium">{item.payeeName}</span>
          <span className="text-caption text-text-muted">{metaText(item.date, item.accountName, view.today)}</span>
        </span>
        <Money amount={item.amount} signed className="font-semibold" />
      </div>
      {item.candidates.map((c) =>
        several ? (
          <button
            key={c.transactionId}
            type="button"
            aria-pressed={c.transactionId === picked}
            onClick={() => setPicked(c.transactionId)}
            className={
              '-mx-2.5 flex cursor-pointer items-start gap-2.5 rounded-lg border-2 px-2 py-1.5 text-left ' +
              (c.transactionId === picked ? 'border-accent bg-accent-tint' : 'border-transparent')
            }
          >
            <EntryBlock entry={c} view={view} />
          </button>
        ) : (
          <div key={c.transactionId} className="flex items-start gap-2.5">
            <EntryBlock entry={c} view={view} />
          </div>
        ),
      )}
      <div className="grid grid-cols-2 gap-2 pt-1">
        <Button variant="secondary" onClick={() => view.separate(item)}>
          {several ? 'Keep separate' : 'Keep both'}
        </Button>
        <Button disabled={!entry} onClick={() => entry && view.merge(item, entry)}>
          Merge
        </Button>
      </div>
    </div>
  )
}

function EntryBlock({ entry, view }: { entry: YourEntry; view: InboxView }) {
  return (
    <>
      <span className="w-16 shrink-0 pt-0.5 text-micro font-semibold text-text-muted">You added</span>
      <span className="flex min-w-0 flex-1 flex-col gap-0.5 border-l-2 border-border-control pl-2.5">
        <span className="truncate text-text-secondary">{entryLabel(entry)}</span>
        <span className="text-caption text-text-muted">{metaText(entry.date, entry.accountName, view.today)}</span>
      </span>
      <Money amount={entry.amount} signed />
    </>
  )
}
