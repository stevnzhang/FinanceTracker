import type { Account } from '../../features/accounts/accountTypes'
import { GroupHeading, LinkLine } from '../../features/inbox/InboxParts'
import { useToday } from '../../features/ledger/useLedger'
import type { Category, Payee } from '../../features/quick-add/useQuickAddData'
import { TransactionListRow, TransactionTableHeader, TransactionTableRow, type RowNames } from '../../features/transactions/TransactionRow'
import { SwipeCard } from '../../features/review/SwipeCard'
import type { Transaction } from '../../features/transactions/useTransactions'
import { AmountInput } from '../AmountInput'
import { Button } from '../Button'
import { CategoryIcon } from '../CategoryIcon'
import { Checkbox } from '../Checkbox'
import { addDays, addMonths, dayHeader, shortDay } from '../dates'
import { DayStrip } from '../DayStrip'
import { DueCard } from '../DueCard'
import { WeekStrip } from '../WeekStrip'
import { DropSlot } from '../DropSlot'
import { Icon } from '../Icon'
import { Field, Input } from '../Input'
import { DROPDOWN_BUTTON, DROPDOWN_BUTTON_QUIET } from '../Menu'
import { Money } from '../Money'
import { MonthBars } from '../MonthBars'
import { MonthGrid } from '../MonthGrid'
import { BANK_NAME_CHIP, DAY_HEADER, DROP_ZONE, FORM_ROW, FORM_ROW_LABEL, FORM_ROWS, KEY_CHIP, LIST_CARD, NAV_BADGE, SETTINGS_ROW, TAG_DASHED, TAG_WARNING } from '../patterns'
import { SwipeRow } from '../SwipeRow'
import { Section, Labelled } from './parts'
import { useState, type ComponentProps } from 'react'

const DUE: Record<number, Omit<ComponentProps<typeof DueCard>, 'onClick'>> = {
  1: { name: 'Paycheck', icon: 'dollar', kind: 'income', amount: 3000 },
  4: { name: 'Rent', icon: 'rent', kind: 'expense', amount: -1800 },
  9: { name: 'Visa', icon: 'card', kind: 'transfer', amount: -200 },
}

export function PatternsSection() {
  const [saving, setSaving] = useState(true)
  const [swiped, setSwiped] = useState(0)

  return (
    <Section id="patterns" title="Patterns" note="How the pieces combine on a screen.">
      <div className="grid gap-5 md:grid-cols-2">
        <Labelled label="Form rows (phone edit screens) · a card of rows, the label on the left and a box filling the rest; quiet boxes show their border once touched, and quiet dropdowns stay borderless while their sheet is open" stretch>
          <div className={FORM_ROWS}>
            <label className={FORM_ROW}>
              <span className={FORM_ROW_LABEL}>Payee</span>
              <Input quiet defaultValue="Blue Bottle Coffee" />
            </label>
            <div className={FORM_ROW}>
              <span className={FORM_ROW_LABEL}>Account</span>
              <button type="button" className={DROPDOWN_BUTTON_QUIET}>
                <CategoryIcon icon="card" size="menu" />
                <span className="min-w-0 flex-1 truncate">Visa</span>
                <span aria-hidden="true" className="text-caption text-text-faint">
                  ▾
                </span>
              </button>
            </div>
            <label className={FORM_ROW}>
              <span className={FORM_ROW_LABEL}>Notes</span>
              <Input quiet placeholder="Optional" />
            </label>
          </div>
        </Labelled>
        <Labelled label="Settings rows · label left, control right, small buttons" stretch>
          <div className="flex flex-col rounded-lg border border-border bg-surface md:px-4">
            <label className={SETTINGS_ROW + ' cursor-pointer'}>
              <span className="text-text-muted">Counts as saving</span>
              <Checkbox checked={saving} onChange={setSaving} />
            </label>
            <div className={SETTINGS_ROW}>
              <span className="text-text-muted">Archive account</span>
              <Button variant="warning" size="small">
                Archive
              </Button>
            </div>
            <div className={SETTINGS_ROW}>
              <span className="flex flex-col gap-0.5">
                <span className="text-text-muted">Delete account</span>
                <span className="text-caption text-text-muted">Only while it has no transactions</span>
              </span>
              <Button variant="danger" size="small">
                Delete
              </Button>
            </div>
          </div>
        </Labelled>
        <Labelled label="List rows · icon, two lines, amount; › opens another screen" stretch>
          <div className="flex flex-col rounded-lg border border-border bg-surface">
            {(
              [
                ['restaurants', 'Blue Bottle Coffee', 'Restaurants · Visa', -6.5, 'expense'],
                ['paycheck', 'Acme Corp', 'Paycheck · Checking', 3000, 'income'],
                ['misc', 'Transfer → Savings', 'Checking', -500, 'transfer'],
              ] as const
            ).map(([icon, name, detail, amount, kind]) => (
              <div key={name} className="flex min-h-17 items-center gap-3 border-b border-divider px-3.5 py-2.5 last:border-0 md:min-h-14 md:px-3">
                <CategoryIcon icon={icon} kind={kind} />
                <span className="flex min-w-0 flex-1 flex-col gap-0.5">
                  <span className="truncate font-medium">{name}</span>
                  <span className="truncate text-caption text-text-muted">{detail}</span>
                </span>
                <Money amount={amount} signed={kind !== 'expense'} transfer={kind === 'transfer'} />
                <span aria-hidden="true" className="text-title text-chevron">
                  ›
                </span>
              </div>
            ))}
          </div>
        </Labelled>
        <TransactionListDemo />
        <Labelled label="Chips · a bank's name for a payee, and a key in the list of shortcuts">
          <span className="flex items-center gap-3">
            <span className={BANK_NAME_CHIP}>UBER *TRIP</span>
            <kbd className={KEY_CHIP}>N</kbd>
          </span>
        </Labelled>
        <Labelled label="Inbox badge · the number waiting, on the Inbox place in the sidebar and tab bar">
          <span className={NAV_BADGE}>12</span>
        </Labelled>
        <Labelled label="Inbox line · joins the rows of one payee that share a choice; solid green on the row you chose on">
          <div className={LIST_CARD}>
            {[0, 1, 2].map((i) => (
              <div key={i} className="relative flex min-h-16 items-center gap-2.5 border-b border-divider px-5 last:border-0">
                <LinkLine up={i > 0} down={i < 2} />
                <Checkbox checked={false} onChange={() => {}} aria-label="Select" className="mr-0.5" />
                <span className="relative flex">
                  <CategoryIcon icon="restaurants" size="row" selected={i === 0} />
                </span>
                <span className="font-medium">Blue Bottle Coffee</span>
              </div>
            ))}
          </div>
        </Labelled>
        <Labelled label="Inbox group heading · the day header's look over a group of rows; taller when it holds that group's Confirm all" stretch>
          <div>
            <GroupHeading title="Choose category" count={3} />
            <GroupHeading title="Check category · Money out" count={3} onConfirmAll={() => {}} tickAll={<Checkbox checked onChange={() => {}} aria-label="Select all" />} />
          </div>
        </Labelled>
        <Labelled label="Import tags · for the unusual only; an already imported row has its amount struck through and muted" stretch>
          <div className="flex flex-col rounded-lg border border-border bg-surface">
            <div className="flex h-11 items-center gap-3 border-b border-divider px-3.5 text-label">
              <span className="flex-1 truncate font-mono text-caption">CHIPOTLE ONLINE</span>
              <span className={TAG_WARNING}>Possible duplicate</span>
              <Money amount={-12.85} signed className="font-semibold" />
            </div>
            <div className="flex h-11 items-center gap-3 px-3.5 text-label">
              <span className="flex-1 truncate font-mono text-caption text-text-muted">TRADER JOE S</span>
              <span className={TAG_DASHED}>Already imported</span>
              <Money amount={-45.2} className="font-semibold text-text-muted line-through" />
            </div>
          </div>
        </Labelled>
        <Labelled label="Drop zone · where CSV files are dropped, with a secondary button to choose them" stretch>
          <div className={DROP_ZONE}>
            <Icon name="upload" size={22} className="text-text-muted" />
            <span className="text-body font-medium">Drop CSV files here</span>
            <Button variant="secondary">Choose files</Button>
          </div>
        </Labelled>
        <Labelled label="Entry form · amount first, labelled fields, Save pinned at the bottom" stretch>
          <div className="flex flex-col gap-4 rounded-lg border border-border p-4">
            <Field label="Amount">
              <AmountInput sign="−" value="6.50" onChange={() => {}} />
            </Field>
            <Field label="Payee">
              <Input defaultValue="Blue Bottle Coffee" />
            </Field>
            <div className="grid grid-cols-2 gap-3">
              <Field label="Account">
                <button type="button" className={DROPDOWN_BUTTON}>
                  <span className="min-w-0 flex-1 truncate">Checking</span>
                  <span aria-hidden="true" className="text-caption text-text-faint">
                    ▾
                  </span>
                </button>
              </Field>
              <Field label="Date">
                <button type="button" className={DROPDOWN_BUTTON}>
                  <span className="min-w-0 flex-1 truncate">Today, Dec 16</span>
                  <span aria-hidden="true" className="text-caption text-text-faint">
                    ▾
                  </span>
                </button>
              </Field>
            </div>
            <Field label="Note">
              <Input placeholder="Optional" />
            </Field>
            <div className="flex justify-end border-t border-divider pt-4">
              <Button>Save</Button>
            </div>
          </div>
        </Labelled>
        <Labelled label="Swipe row (phone) · swipe left to confirm (green), archive (orange) or delete (red); a tap opens it" stretch>
          <div className={LIST_CARD}>
            {(['Confirm', 'Archive', 'Delete'] as const).map((action) => (
              <SwipeRow
                key={action}
                label={action}
                action={action}
                tone={action === 'Confirm' ? 'accent' : action === 'Archive' ? 'warning' : 'danger'}
                onOpen={() => {}}
                onSwipe={() => Promise.resolve(false)}
              >
                {action}
              </SwipeRow>
            ))}
          </div>
        </Labelled>
        <Labelled label="Swipe card (phone) · swipe right for Reviewed, left for Skip, or use the buttons; the next card waits under it" stretch>
          <div className="flex flex-col gap-3 overflow-x-clip px-4">
            <SwipeCard key={swiped} behind="Next card" onRight={() => setSwiped(swiped + 1)} onLeft={() => setSwiped(swiped + 1)}>
              Card {swiped + 1}
            </SwipeCard>
          </div>
        </Labelled>
        <Labelled label="Links to other screens · small text with ›" stretch>
          <div className="flex flex-col items-start gap-2 rounded-lg border border-border p-4">
            <Button variant="quiet" size="small">
              All categories ›
            </Button>
            <span className="text-caption text-text-muted">Phone back and forward is Safari's own edge swipe; the app adds none.</span>
          </div>
        </Labelled>
      </div>
    </Section>
  )
}

// Made-up rows for the transaction list demo
const DEMO_NAMES: RowNames = {
  accounts: new Map(
    [
      ['chk', 'Checking'],
      ['visa', 'Visa'],
    ].map(([id, name]) => [id, { id, name } as Account]),
  ),
  categories: new Map(
    (
      [
        ['rest', 'Restaurants', 'restaurants', 'Expense'],
        ['pay', 'Paycheck', 'paycheck', 'Income'],
      ] as const
    ).map(([id, name, icon, kind]) => [id, { id, name, icon, kind, role: null } as Category]),
  ),
  payees: new Map(
    [
      ['bb', 'Blue Bottle Coffee'],
      ['emp', 'Employer'],
    ].map(([id, name]) => [id, { id, name } as Payee]),
  ),
}

const demoRow = (id: string, date: string, accountId: string, amount: number, payeeId: string | null, categoryId: string | null, extra: Partial<Transaction> = {}) =>
  ({
    id, accountId, date, amount, payeeId, notes: null, originalAmount: null, originalCurrency: null, dayOrder: 0,
    transferGroupId: null, transferAccountId: null, review: 'Reviewed', lines: categoryId ? [{ categoryId, amount }] : [], ...extra,
  }) as Transaction

function TransactionListDemo() {
  const today = useToday()
  const [direction, setDirection] = useState<'desc' | 'asc' | null>(null)
  const day = addDays(today, -1)
  const rows = [
    demoRow('a', day, 'chk', -200, null, null, { transferGroupId: 'g', transferAccountId: 'visa' }),
    demoRow('b', day, 'visa', -6.5, 'bb', 'rest', { notes: 'Added on phone' }),
    demoRow('c', day, 'chk', 3000, 'emp', 'pay'),
  ]
  const shown = direction ? [...rows].sort((x, y) => (direction === 'desc' ? 1 : -1) * (Math.abs(y.amount) - Math.abs(x.amount))) : rows
  const next = { desc: 'asc', asc: null, none: 'desc' } as const
  return (
    <>
      <Labelled label="Transaction table (desktop) · day headers, sortable Amount; sorted by amount it drops the headers and shows a Date column" stretch>
        <div className="overflow-hidden rounded-lg border border-border bg-surface">
          <TransactionTableHeader amountSort={direction} onSortAmount={() => setDirection(next[direction ?? 'none'])} />
          {!direction && <h4 className={DAY_HEADER}>{dayHeader(day, today)}</h4>}
          <div className="flex flex-col px-2 pb-1.5">
            {shown.map((t) => (
              <TransactionTableRow
                key={t.id}
                transaction={t}
                names={DEMO_NAMES}
                accountChosen={false}
                date={direction ? shortDay(t.date, today) : undefined}
                details={{ open: false, onOpen: () => {} }}
              />
            ))}
          </div>
        </div>
      </Labelled>
      <Labelled
        label="Details (desktop) · the Details button opens the details panel (details wide, beside the list, staying in view as it scrolls); while it is open the Account column hides and the button keeps only its icon. The panel is a form like the phone's edit screen: Date, Account (From and To for a transfer), Notes, History (5 newest, then Show all), Delete transaction, and Cancel and Save pinned at its foot"
        stretch
      >
        <div className="overflow-hidden rounded-lg border border-border bg-surface">
          <TransactionTableHeader amountSort={null} onSortAmount={() => {}} narrow />
          <div className="flex flex-col px-2 py-1.5">
            {rows.map((t) => (
              <TransactionTableRow key={t.id} transaction={t} names={DEMO_NAMES} accountChosen={false} narrow details={{ open: t.id === 'b', onOpen: () => {} }} />
            ))}
          </div>
        </div>
      </Labelled>
      <Labelled label="Transaction list (phone) · a card per day under its header (LIST_CARD); a transfer reads From → To, neutral" stretch>
        <div className="flex flex-col">
          <h4 className={DAY_HEADER}>{dayHeader(day, today, { short: true })}</h4>
          <div className={LIST_CARD}>
            {rows.map((t) => (
              <TransactionListRow key={t.id} transaction={t} names={DEMO_NAMES} accountChosen={false} />
            ))}
          </div>
        </div>
      </Labelled>
      <Labelled label="Day strip (Recurring, desktop) · one row from today, as many days as fit, a DueCard for each thing expected" stretch>
        <DayStrip today={today} days={Array.from({ length: 28 }, (_, i) => ({ date: addDays(today, i), due: DUE[i] && <DueCard {...DUE[i]} onClick={() => {}} /> }))} />
      </Labelled>
      <Labelled label="Week strip (Recurring, phone) · this week over the next, a dot where something is due and a $ on a payday; the card opens the calendar" stretch>
        <div className={LIST_CARD + ' px-2 py-3'}>
          <WeekStrip
            today={today}
            marks={
              new Map([
                [addDays(today, 1), { due: true, payday: false }],
                [addDays(today, 4), { due: false, payday: true }],
                [addDays(today, 6), { due: true, payday: true }],
              ])
            }
          />
        </div>
      </Labelled>
      <Labelled label="Month bars (a recurring item) · the last 12 months, each amount over its bar; scrolls sideways, starting at the newest" stretch>
        <MonthBars label="By month" months={Array.from({ length: 12 }, (_, i) => ({ month: addMonths(today, i - 11), amount: [0, 0, 60, 60, 60, 72.5, 60, 0, 60, 60, 85, 60][i] }))} />
      </Labelled>
      <Labelled label="Month grid (Recurring calendar) · Sunday first; paid ticked, expected muted; a tap picks a day" stretch>
        <MonthGrid month={today.slice(0, 7)} today={today} marks={new Map([[today, [{ label: 'Landlord', paid: true }, { label: 'Netflix', paid: false }]]])} selected={null} onSelect={() => {}} />
      </Labelled>
      <Labelled label="Moving a row · desktop picks it up by the grip handle (shown on hover or focus), phones by pressing and holding; the row lifts (shadow-lifted) and DropSlot shows where it will land, even on another day" stretch>
        <div className="flex flex-col gap-3">
          <div className="flex flex-col rounded-lg border border-border bg-surface px-2 py-1.5">
            <TransactionTableRow transaction={rows[1]} names={DEMO_NAMES} accountChosen={false} lifted />
            <DropSlot size="table" />
            <TransactionTableRow transaction={rows[2]} names={DEMO_NAMES} accountChosen={false} dragKey="c" grip={{ onPointerDown: () => {}, onKeyDown: () => {} }} />
          </div>
          <div className={LIST_CARD}>
            <DropSlot size="list" />
            <TransactionListRow transaction={rows[2]} names={DEMO_NAMES} accountChosen={false} />
          </div>
          <TransactionListRow transaction={rows[1]} names={DEMO_NAMES} accountChosen={false} lifted />
        </div>
      </Labelled>
    </>
  )
}
