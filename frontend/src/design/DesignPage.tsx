import { useState, type ReactNode } from 'react'
import { useQuery } from '@tanstack/react-query'
import { api } from '../app/apiClient'
import { useToday } from '../features/ledger/useLedger'
import { CategoryGrid } from '../features/quick-add/CategoryGrid'
import type { Account } from '../features/accounts/accountTypes'
import type { Category, Payee } from '../features/quick-add/useQuickAddData'
import { TransactionListRow, TransactionTableHeader, TransactionTableRow, type RowNames } from '../features/transactions/TransactionRow'
import type { Transaction } from '../features/transactions/useTransactions'
import { AmountInput } from './AmountInput'
import { Button } from './Button'
import { CategoryIcon } from './CategoryIcon'
import { Checkbox } from './Checkbox'
import { DatePicker } from './DatePicker'
import { addDays, dayHeader, entryDate, shortDay } from './dates'
import { Dialog } from './Dialog'
import { CellButton, CellInput, CellText } from './EditableCell'
import { FilterChip } from './FilterChip'
import { FilterPill } from './FilterPill'
import { FullScreen } from './FullScreen'
import { Icon } from './Icon'
import { ICON_NAMES } from './icons'
import { Field, Input, SearchField } from './Input'
import { LoadError } from './LoadError'
import { DROPDOWN_BUTTON, DROPDOWN_BUTTON_QUIET, MenuOption } from './Menu'
import { Money } from './Money'
import { DAY_HEADER, DROP_ZONE, FORM_ROW, FORM_ROW_LABEL, FORM_ROWS, LIST_CARD, NAV_BADGE, SETTINGS_ROW, TAG_DASHED, TAG_WARNING } from './patterns'
import { Picker } from './Picker'
import { SegmentedControl } from './SegmentedControl'
import { Skeleton, SkeletonRow } from './Skeleton'
import { DropSlot } from './DropSlot'
import { SortHeader } from './SortHeader'
import { Tabs } from './Tabs'
import { ToastHost } from './Toast'
import { useToast } from './useToast'

// Hidden reference at /design: every token, component and pattern the screens are built from; sample amounts are made up

const SECTIONS = [
  ['principles', 'Principles'],
  ['color', 'Color'],
  ['type', 'Type'],
  ['space', 'Space and shape'],
  ['sizes', 'Sizes'],
  ['icons', 'Icons'],
  ['buttons', 'Buttons'],
  ['text-boxes', 'Text boxes'],
  ['choices', 'Choices'],
  ['categories', 'Categories'],
  ['money', 'Money and dates'],
  ['dialogs', 'Dialogs and toasts'],
  ['feedback', 'Loading, empty, errors'],
  ['patterns', 'Patterns'],
  ['writing', 'Writing'],
] as const

const PRINCIPLES = [
  ['The number first', "Each screen answers one question, and its key figure is the most visible thing on it."],
  ['One primary action per screen', 'Everything else is secondary or tucked away.'],
  ['Keyboard-first on desktop, thumb-first on phone', 'Each gets its own layout, not one layout shrunk to fit.'],
  ['Color carries meaning only', 'Income, overspending, warnings and the selected state get color; everything else is neutral.'],
  ['Calm density', 'Tabular numerals, aligned columns, generous whitespace, no cards inside cards.'],
  ['Speed is UX', 'Optimistic updates, no spinners for local actions, frequent tasks in one or two steps. When ease and looks conflict, ease wins.'],
  ['Accessible', 'AA contrast, visible focus, labelled controls, nothing told by color alone.'],
  ['Intentional, not template', "If something is there only because a library ships it, it goes."],
] as const

const NEUTRALS = [
  ['bg', 'Page background behind cards'],
  ['surface', 'Cards, sidebar, tab bar, sheets, dialogs'],
  ['surface-subtle', 'Chips, tags, small fills, skeletons'],
  ['surface-hover', 'Row hover on desktop'],
  ['segment-track', 'Behind segmented controls and phone tabs'],
  ['border', 'Card borders, bar edges, group rules'],
  ['border-control', 'Inputs, secondary buttons, chips'],
  ['divider', 'Lines between rows inside a card'],
  ['text', 'Body text and amounts'],
  ['text-secondary', 'Nav labels, secondary values'],
  ['text-muted', 'Labels, dates, hints'],
  ['text-faint', 'Placeholders and decoration only'],
  ['chevron', 'Decorative › beside a label'],
] as const

const MEANING = [
  ['accent', 'Primary buttons, selected, links, income'],
  ['accent-strong', 'Text on accent-tint'],
  ['accent-tint', 'Active nav, selected row and chip'],
  ['accent-chart', 'Selected chart bar, progress'],
  ['accent-soft', 'Other bars, disabled primary'],
  ['icon-circle', 'Behind category icons'],
  ['on-accent', 'Text and icons on accent'],
  ['transfer', 'Transfer icon circle'],
  ['transfer-ink', 'Transfer icon and amount'],
  ['warning', 'Archive, sign out, form errors'],
  ['danger', 'Delete, over budget'],
  ['danger-tint', 'Hover on Delete'],
  ['warning-tint', 'Possible duplicate tag'],
  ['chart-usual', 'Usual month line'],
  ['chart-today', 'Usual by today line'],
  ['toast', 'Toast background'],
  ['toast-action', 'Undo in a toast'],
  ['overlay', 'Behind dialogs and sheets'],
] as const

const TYPE = [
  ['hero', '48 / 700', '40 / 700', 'Home headline figure', 'text-hero font-bold'],
  ['figure', '32 / 700', '36 / 700', 'Account balance, big totals', 'text-figure font-bold'],
  ['title', '22 / 600', '24 / 600', 'Page title', 'text-title font-semibold'],
  ['heading', '16 / 600', '16 / 600', 'Section and card titles', 'text-heading font-semibold'],
  ['body', '14 / 400–500', '15 / 400–500', 'Rows, forms, buttons', 'text-body'],
  ['field', '14 / 400', '16 / 400', 'Text typed into boxes', 'text-field'],
  ['label', '13 / 500', '13 / 500', 'Field labels, chips, small links', 'text-label font-medium'],
  ['caption', '12 / 400', '12 / 400', 'Dates, hints, group labels', 'text-caption'],
  ['micro', '11 / 600', '11 / 500', 'Tab labels, badges', 'text-micro font-semibold'],
] as const

// Written out in full so the build keeps each class
const SPACING = [
  [1, 'w-1'], [2, 'w-2'], [3, 'w-3'], [4, 'w-4'], [5, 'w-5'], [6, 'w-6'], [7, 'w-7'],
  [8, 'w-8'], [9, 'w-9'], [10, 'w-10'], [12, 'w-12'], [14, 'w-14'], [18, 'w-18'],
] as const
const RADII = [
  ['sm', '6', 'Menu items, tags, checkbox', 'rounded-sm'],
  ['md', '8', 'Desktop buttons and inputs', 'rounded-md'],
  ['lg', '12', 'Cards, phone inputs and buttons, toasts', 'rounded-lg'],
  ['xl', '16', 'Dialogs, hero cards', 'rounded-xl'],
  ['sheet', '20', 'Top corners of phone sheets', 'rounded-sheet'],
  ['full', '∞', 'Pills, circles', 'rounded-full'],
] as const
const SHADOWS = [
  ['flat', 'The default: borders only', ''],
  ['popover', 'Dropdowns and calendars', 'shadow-popover'],
  ['dialog', 'Dialogs and sheets', 'shadow-dialog'],
  ['fab', 'The phone + button', 'shadow-fab'],
  ['segment', 'The chosen segment', 'shadow-segment'],
  ['lifted', 'A row being dragged', 'shadow-lifted'],
] as const
const SIZES = [
  ['Touch target (phone)', 'At least 44px; rows 52–68px'],
  ['Desktop row', 'About 44px; controls 32–44px'],
  ['Buttons', 'Default 44 / 36 · small 36 / 32 · large 56 / 44 (phone / desktop)'],
  ['Inputs and dropdowns', '52px on phone, 44px on desktop'],
  ['Amount box', '64px on phone, 56px on desktop'],
  ['Checkbox', '18px'],
  ['Category icon', '40 in lists · 44 in the icon grid · 46 in pickers · 28 in desktop menus · 32 in desktop table rows'],
  ['Filter chip', '34px pill on desktop'],
  ['Icons', 'Outline, 1.8px stroke, 16–22px'],
  ['Dialog', '480px wide (760px for import), 96px from the top; a bottom sheet on phone'],
  ['Calendar', 'Days 44px on phone, 36px on desktop; panel 304px'],
  ['Sidebar · list pane', '232px (72 collapsed) · 340px'],
  ['Phone header · tab bar · + button', '56 · 84 · 52px'],
] as const

const WRITING = [
  ['Say exactly what happens', 'Import 42 transactions', 'Proceed'],
  ['Sentence case', 'Add account', 'Add Account'],
  ['Plain words', 'You owe $150.00', 'Liability balance −150.00'],
  ['Errors say what to do', 'Pick two different accounts', 'Invalid input'],
  ['Toasts are one short sentence', 'Archived Visa', 'The account was archived successfully.'],
] as const

const sampleCategory = (name: string, icon: string, kind: Category['kind']): Category => ({
  id: name, name, icon, kind, isFixed: false, role: null, archived: false, mergedIntoId: null,
})
const INCOME = [sampleCategory('Paycheck', 'paycheck', 'Income'), sampleCategory('Interest', 'percent', 'Income'), sampleCategory('Rewards', 'rewards', 'Income')]
const SPENDING = ['Groceries', 'Restaurants', 'Rent', 'Shopping', 'Travel', 'Health', 'Gifts', 'Misc'].map((n) =>
  sampleCategory(n, n.toLowerCase(), 'Expense'),
)

export function DesignPage() {
  const health = useQuery({
    queryKey: ['health'],
    queryFn: async () => (await api.GET('/api/health')).data?.status ?? 'unavailable',
  })

  return (
    <main className="mx-auto flex max-w-content flex-col gap-5 p-4 md:px-9 md:py-7">
      <header className="flex flex-col gap-2">
        <div className="flex items-baseline justify-between gap-4">
          <h1 className="text-title font-semibold">Design system</h1>
          <span className="text-caption text-text-muted">
            API: {health.isPending ? 'checking…' : health.isError ? 'unreachable' : health.data}
          </span>
        </div>
        <p className="max-w-150 text-body text-text-muted">
          Every screen is built from what is on this page and nothing else. If a screen needs something new, it is added here first.
        </p>
        <nav aria-label="Sections" className="flex flex-wrap gap-x-4 gap-y-1 pt-1">
          {SECTIONS.map(([id, label]) => (
            <a key={id} href={`#${id}`} className="text-label text-accent">
              {label}
            </a>
          ))}
        </nav>
      </header>

      <Section id="principles" title="Principles" note="Every screen and component is checked against these.">
        <ol className="grid gap-x-6 gap-y-3 md:grid-cols-2">
          {PRINCIPLES.map(([name, text], i) => (
            <li key={name} className="flex gap-3">
              <span className="w-4 shrink-0 text-label font-semibold text-accent">{i + 1}</span>
              <span className="flex flex-col gap-0.5">
                <span className="font-semibold">{name}</span>
                <span className="text-caption text-text-muted">{text}</span>
              </span>
            </li>
          ))}
        </ol>
      </Section>

      <Section id="color" title="Color" note="Neutrals for structure; color only where it means something. Light theme only for now.">
        <Sub>Neutrals</Sub>
        <Swatches colors={NEUTRALS} />
        <Sub>Meaning</Sub>
        <Swatches colors={MEANING} />
      </Section>

      <Section id="type" title="Type" note="Inter, sentence case, tabular numerals for every amount. Sizes are desktop / phone.">
        {TYPE.map(([name, desktop, phone, use, cls]) => (
          <div key={name} className="flex flex-col gap-1 border-b border-divider py-2.5 last:border-0 md:flex-row md:items-baseline md:gap-4">
            <span className="flex shrink-0 flex-col md:w-52">
              <code className="text-label font-semibold">{name}</code>
              <span className="text-caption text-text-muted">
                {desktop} · {phone} · {use}
              </span>
            </span>
            <span className={`${cls} min-w-0 truncate`}>Flexible spending $1,981.90</span>
          </div>
        ))}
      </Section>

      <Section id="space" title="Space and shape" note="A fixed 4px scale: p-1 is 4px on every screen. Page padding 28 × 36 on desktop, 16 on phone; cards 18–20 inside, 16–20 apart.">
        <Sub>Spacing steps</Sub>
        <div className="flex flex-col gap-1.5">
          {SPACING.map(([step, cls]) => (
            <div key={step} className="flex items-center gap-3">
              <code className="w-16 shrink-0 text-caption text-text-muted">
                {step} · {step * 4}px
              </code>
              <span className={`h-3 rounded-sm bg-accent-soft ${cls}`} />
            </div>
          ))}
        </div>
        <Sub>Corners</Sub>
        <div className="grid grid-cols-2 gap-4 sm:grid-cols-3 md:grid-cols-6">
          {RADII.map(([name, px, use, cls]) => (
            <div key={name} className="flex flex-col gap-1.5">
              <span className={`h-14 border border-border-control bg-surface-subtle ${cls}`} />
              <code className="text-label font-semibold">
                {name} <span className="font-normal text-text-muted">{px}</span>
              </code>
              <span className="text-caption text-text-muted">{use}</span>
            </div>
          ))}
        </div>
        <Sub>Elevation</Sub>
        <div className="grid grid-cols-2 gap-4 bg-bg p-4 sm:grid-cols-3 md:grid-cols-5">
          {SHADOWS.map(([name, use, cls]) => (
            <div key={name} className={`flex h-20 flex-col justify-end gap-0.5 rounded-lg border border-border bg-surface p-3 ${cls}`}>
              <code className="text-label font-semibold">{name}</code>
              <span className="text-caption text-text-muted">{use}</span>
            </div>
          ))}
        </div>
        <Sub>Motion</Sub>
        <p className="text-body text-text-muted">
          <code>fast</code> 120 ms for hovers and small changes, <code>base</code> 200 ms for sheets and panels. Motion explains a change, never
          decorates; it is turned off when the device asks for reduced motion.
        </p>
      </Section>

      <Section id="sizes" title="Sizes">
        {SIZES.map(([name, value]) => (
          <Row key={name} label={name}>
            {value}
          </Row>
        ))}
      </Section>

      <Section id="icons" title="Icons" note="Outline, 1.8px stroke. Always beside a text label or inside a labelled control.">
        <div className="grid grid-cols-4 gap-3 sm:grid-cols-6 md:grid-cols-9">
          {ICON_NAMES.map((n) => (
            <div key={n} className="flex flex-col items-center gap-1 text-text-secondary">
              <Icon name={n} />
              <code className="text-micro text-text-muted">{n}</code>
            </div>
          ))}
        </div>
      </Section>

      <ButtonsSection />
      <TextBoxesSection />
      <ChoicesSection />

      <Section
        id="categories"
        title="Categories"
        note="Every category has an icon in a round circle. Pickers are grids of circles with the full name below, 4 to a row everywhere; long names wrap, never cut off. Received lists Income first, each group under a quiet label and a rule."
      >
        <div className="flex flex-wrap items-center gap-4">
          <Labelled label="Spending">
            <CategoryIcon icon="groceries" />
          </Labelled>
          <Labelled label="Income">
            <CategoryIcon icon="paycheck" kind="income" />
          </Labelled>
          <Labelled label="Transfer">
            <CategoryIcon icon="misc" kind="transfer" />
          </Labelled>
          <Labelled label="No category yet">
            <CategoryIcon icon="unknown" kind="unknown" />
          </Labelled>
          <Labelled label="Grid 44">
            <CategoryIcon icon="restaurants" size="grid" />
          </Labelled>
          <Labelled label="Picker 46">
            <CategoryIcon icon="restaurants" size="picker" />
          </Labelled>
          <Labelled label="Selected">
            <CategoryIcon icon="restaurants" size="picker" selected />
          </Labelled>
          <Labelled label="Menu">
            <CategoryIcon icon="bank" size="menu" />
          </Labelled>
        </div>
        <CategoryPickerDemo />
      </Section>

      <MoneySection />
      <DialogsSection />
      <FeedbackSection />
      <PatternsSection />

      <Section id="writing" title="Writing" note="Short, plain and specific. The words from the glossary, never jargon.">
        <div className="flex flex-col">
          {WRITING.map(([rule, good, bad]) => (
            <div key={rule} className="flex flex-col gap-1 border-b border-divider py-2.5 last:border-0 md:flex-row md:gap-4">
              <span className="font-semibold md:w-60 md:shrink-0">{rule}</span>
              <span className="flex flex-1 flex-wrap gap-x-4 gap-y-1">
                <span className="flex items-center gap-1.5 text-accent-strong">
                  <Icon name="check" size={16} className="text-accent" />
                  {good}
                </span>
                <span className="text-text-muted line-through">{bad}</span>
              </span>
            </div>
          ))}
        </div>
      </Section>
      <ToastHost />
    </main>
  )
}

function ButtonsSection() {
  return (
    <Section
      id="buttons"
      title="Buttons"
      note="Every button is a Button. One primary per screen; warning for archive and sign out, danger for delete. Hover and focus are live."
    >
      <div className="flex flex-col">
        {(
          [
            ['primary', 'Save', 'The one main action'],
            ['secondary', 'Cancel', 'Everything else'],
            ['quiet', 'All categories ›', 'Links and small actions'],
            ['warning', 'Archive', 'Archive, sign out'],
            ['danger', 'Delete', 'Delete (undo by toast)'],
            ['attention', 'Choose category', 'A choice still missing'],
          ] as const
        ).map(([variant, label, use]) => (
          <div key={variant} className="flex flex-col gap-2 border-b border-divider py-3 last:border-0 md:flex-row md:items-center md:gap-4">
            <span className="flex flex-col md:w-40 md:shrink-0">
              <code className="text-label font-semibold">{variant}</code>
              <span className="text-caption text-text-muted">{use}</span>
            </span>
            <span className="flex flex-wrap items-center gap-3">
              <Button variant={variant}>{label}</Button>
              <Button variant={variant} size="small">
                {label}
              </Button>
              <Button variant={variant} disabled>
                {label}
              </Button>
            </span>
          </div>
        ))}
      </div>
      <Sub>Sizes</Sub>
      <Row label="default · 44 / 36">Forms and page headers</Row>
      <Row label="small · 36 / 32">Actions inside a settings or list row; the tap area stays 44px</Row>
      <Row label="large · 56 / 44">The full-width main action at the bottom of a phone sheet or the sign-in card</Row>
      <div className="max-w-90 pt-2">
        <Button size="large">Save −$6.50</Button>
      </div>
    </Section>
  )
}

function TextBoxesSection() {
  const [amount, setAmount] = useState('')
  const [small, setSmall] = useState('2000')
  const [big, setBig] = useState('45.00')

  return (
    <Section
      id="text-boxes"
      title="Text boxes"
      note="Input and AmountInput for everything typed, the password included. Text in boxes is 16px on phone so Safari never zooms. The label wraps the box."
    >
      <div className="grid gap-4 md:grid-cols-2">
        <Field label="Payee">
          <Input placeholder="Who was it?" />
        </Field>
        <Field label="Payee" hint="Filled from Uber">
          <Input defaultValue="Uber" />
        </Field>
        <Field label="Name" error="That name is already in use">
          <Input defaultValue="Checking" aria-invalid />
        </Field>
        <Field label="Disabled">
          <Input disabled value="Opening balance is set on the account" />
        </Field>
        <Field label="Amount · large">
          <AmountInput sign="−" value={amount} onChange={setAmount} />
        </Field>
        <Field label="Amount · large, with a suggestion">
          <AmountInput
            value=""
            onChange={() => {}}
            suffix={
              <span className="flex h-11 shrink-0 items-center rounded-full border border-accent-soft bg-accent-tint px-3.5 text-label font-semibold text-accent-strong md:h-8 md:px-3">
                Pay off $150.00
              </span>
            }
          />
        </Field>
        <Field label="Amount · big, centered and underlined at the top of a phone edit screen">
          <AmountInput size="big" sign="−" value={big} onChange={setBig} />
        </Field>
        <Field label="Input · quiet, no border until hovered or focused (rows of an edit screen)">
          <Input quiet defaultValue="Dinner with Alex" />
        </Field>
        <Field label="Amount · field size">
          <AmountInput size="field" value={small} onChange={setSmall} />
        </Field>
        <Field label="SearchField · list search, the icon inside the box">
          <SearchField placeholder="Search payee, notes, amount" />
        </Field>
      </div>
      <EditableCellDemo />
    </Section>
  )
}

function EditableCellDemo() {
  const [payee, setPayee] = useState('Blue Bottle Coffee')
  const [editing, setEditing] = useState(false)
  return (
    <Labelled label="Editable cells · desktop table cells that change in place: text until hovered, a box on hover or while open, a green box while typing (Enter or leaving saves, Esc cancels); CellText lines up what can't change" stretch>
      <div className="grid grid-cols-4 items-center gap-x-1 rounded-md border border-border p-2">
        {editing ? (
          <CellInput
            initial={payee}
            aria-label="Payee"
            onCommit={(text) => {
              setPayee(text.trim() || payee)
              setEditing(false)
            }}
            onCancel={() => setEditing(false)}
          />
        ) : (
          <CellButton className="font-medium" onClick={() => setEditing(true)}>
            {payee}
          </CellButton>
        )}
        <CellButton open>Restaurants</CellButton>
        <CellText className="text-text-muted">Transfer</CellText>
        <CellButton align="end">
          <Money amount={-6.5} signed className="font-semibold" />
        </CellButton>
      </div>
    </Labelled>
  )
}

function ChoicesSection() {
  const today = useToday()
  const [kind, setKind] = useState<'out' | 'in' | 'move'>('out')
  const [tab, setTab] = useState<'activity' | 'settings'>('activity')
  const [account, setAccount] = useState<'chk' | 'visa'>('chk')
  const [day, setDay] = useState(today)
  const [on, setOn] = useState(true)
  const [off, setOff] = useState(false)
  const accounts = [
    { value: 'chk' as const, label: 'Checking ••4410', detail: 'Balance $2,500.00', icon: 'bank' as const },
    { value: 'visa' as const, label: 'Visa ••0423', detail: 'You owe $150.00', icon: 'card' as const },
  ]
  const chosen = accounts.find((a) => a.value === account)

  return (
    <Section
      id="choices"
      title="Choices"
      note="Never the browser's select or date box: dropdowns are Picker and dates DatePicker, a panel on desktop and a bottom sheet on phone."
    >
      <div className="grid gap-5 md:grid-cols-2">
        <Labelled label="SegmentedControl · two or three choices" stretch>
          <SegmentedControl
            label="Kind"
            options={[
              { value: 'out', label: 'Spent' },
              { value: 'in', label: 'Received' },
              { value: 'move', label: 'Transfer' },
            ]}
            value={kind}
            onChange={setKind}
          />
        </Labelled>
        <Labelled label="Tabs · segmented on phone, underlined on desktop" stretch>
          <Tabs
            label="Account"
            tabs={[
              { value: 'activity', label: 'Recent activity' },
              { value: 'settings', label: 'Settings' },
            ]}
            value={tab}
            onChange={setTab}
          />
        </Labelled>
        <Labelled label="Picker" stretch>
          <Picker title="Account" options={accounts} value={account} onChange={setAccount}>
            {(trigger) => (
              <button type="button" {...trigger} className={DROPDOWN_BUTTON}>
                <CategoryIcon icon={chosen?.icon ?? 'bank'} size="menu" />
                <span className="min-w-0 flex-1 truncate">{chosen?.label}</span>
                <span aria-hidden="true" className="text-caption text-text-faint">
                  ▾
                </span>
              </button>
            )}
          </Picker>
        </Labelled>
        <Labelled label="DatePicker" stretch>
          <DatePicker title="Date" value={day} today={today} max={today} onChange={setDay}>
            {(trigger) => (
              <button type="button" {...trigger} className={DROPDOWN_BUTTON}>
                {entryDate(day, today)}
              </button>
            )}
          </DatePicker>
        </Labelled>
        <Labelled label="Menu rows · 64 on phone, 44 on desktop" stretch>
          <div className="flex flex-col rounded-lg border border-border bg-surface p-1.5 shadow-popover">
            {accounts.map((a) => (
              <MenuOption key={a.value} label={a.label} detail={a.detail} icon={a.icon} selected={a.value === account} onSelect={() => setAccount(a.value)} />
            ))}
            <MenuOption label="Savings ••7781" detail="Disabled: already the other side of the transfer" icon="savings" disabled onSelect={() => {}} />
          </div>
        </Labelled>
        <FilterChipDemo />
        <Labelled label="FilterPill · phone list filters: Month, Sort and Filter open sheets; inside the Filter sheet each is one choice" stretch>
          <div className="flex flex-wrap items-center gap-2">
            <FilterPill>
              All months
              <Icon name="chevronDown" size={16} />
            </FilterPill>
            <FilterPill on>
              <Icon name="sortOrder" size={16} />
              Largest
            </FilterPill>
            <FilterPill on>
              <Icon name="filter" size={16} />
              Filter · 2
            </FilterPill>
            <FilterPill>Spending</FilterPill>
          </div>
        </Labelled>
        <Labelled label="SortHeader · a table column that sorts; each click moves on, and off again" stretch>
          <SortHeaderDemo />
      <TooltipDemo />
        </Labelled>
        <Labelled label="Checkbox · the whole label is the tap target" stretch>
          <div className="flex flex-col gap-3">
            <label className="flex cursor-pointer items-center gap-2.5">
              <Checkbox checked={on} onChange={setOn} />
              Counts as saving
            </label>
            <label className="flex cursor-pointer items-center gap-2.5">
              <Checkbox checked={off} onChange={setOff} />
              Keep me signed in
            </label>
            <label className="flex cursor-not-allowed items-center gap-2.5 text-text-muted">
              <Checkbox checked={false} onChange={() => {}} disabled />
              Disabled
            </label>
          </div>
        </Labelled>
      </div>
    </Section>
  )
}

function FilterChipDemo() {
  const [month, setMonth] = useState<string | null>(null)
  const [type, setType] = useState<string | null>('spending')
  return (
    <Labelled label="FilterChip · desktop list filters; green while one narrows the list, faded when it can't apply; a line under All" stretch>
      <div className="flex flex-wrap items-center gap-2">
        <FilterChip
          label="Month"
          allLabel="All months"
          groups={[{ options: [{ value: '2027-01', label: 'January 2027' }, { value: '2026-12', label: 'December 2026' }] }]}
          value={month}
          onChange={setMonth}
        />
        <FilterChip
          label="Type"
          allLabel="All types"
          allShort="All"
          groups={[{ options: [{ value: 'spending', label: 'Spending' }, { value: 'income', label: 'Income' }, { value: 'transfers', label: 'Transfers' }] }]}
          value={type}
          onChange={setType}
        />
        <FilterChip<string>
          label="Category"
          allLabel="All categories"
          allShort="All"
          groups={[
            { label: 'Spending', options: [{ value: 'r', label: 'Restaurants', icon: 'restaurants' }] },
            { label: 'Income', income: true, options: [{ value: 'p', label: 'Paycheck', icon: 'paycheck', income: true }] },
          ]}
          value={null}
          onChange={() => {}}
        />
        <FilterChip label="Category" allLabel="All categories" allShort="All" groups={[]} value={null} onChange={() => {}} disabled />
      </div>
    </Labelled>
  )
}

function SortHeaderDemo() {
  const [direction, setDirection] = useState<'desc' | 'asc' | null>(null)
  const next = { desc: 'asc', asc: null, none: 'desc' } as const
  const titles = { desc: 'Amount: High to Low', asc: 'Amount: Low to High', none: 'Sort by amount' } as const
  return (
    <div className="flex">
      <SortHeader label="Amount" direction={direction} title={titles[direction ?? 'none']} onClick={() => setDirection(next[direction ?? 'none'])} />
    </div>
  )
}

function TooltipDemo() {
  return (
    <Labelled label="Tooltip · add data-tooltip to any element; shows the moment it is hovered or focused from the keyboard (desktop). Never the native title attribute">
      <div className="flex">
        <Button variant="secondary" size="small" data-tooltip="Dinner with Alex">
          <Icon name="note" size={16} />
          Hover me
        </Button>
      </div>
    </Labelled>
  )
}

function CategoryPickerDemo() {
  const [value, setValue] = useState<string | null>('Misc')
  const [received, setReceived] = useState(true)
  const groups = received
    ? [
        { label: 'Income', income: true, categories: INCOME },
        { label: 'Spending', hint: 'Refunds and paybacks', categories: SPENDING },
      ]
    : [{ label: 'Spending', categories: SPENDING }]

  return (
    <div className="flex flex-col gap-3 rounded-lg border border-border p-4">
      <SegmentedControl
        label="Kind"
        options={[
          { value: 'out', label: 'Spent' },
          { value: 'in', label: 'Received' },
        ]}
        value={received ? 'in' : 'out'}
        onChange={(v) => setReceived(v === 'in')}
      />
      <CategoryGrid groups={groups} value={value} onChange={setValue} />
    </div>
  )
}

function MoneySection() {
  const today = useToday()
  const days = [today, addDays(today, -1), addDays(today, -3), `${Number(today.slice(0, 4)) - 1}-12-28`]

  return (
    <Section
      id="money"
      title="Money and dates"
      note="Always Money, never hand-formatted. Money out has a minus in neutral text; money in a plus in green. Lists never abbreviate."
    >
      <Row label="Out">
        <Money amount={-42.5} />
      </Row>
      <Row label="In, signed">
        <Money amount={3000} signed />
      </Row>
      <Row label="Transfer">
        <Money amount={-500} signed transfer />
      </Row>
      <Row label="Zero">
        <Money amount={0} signed />
      </Row>
      <Row label="Balance">
        <Money amount={12408.37} className="text-figure font-bold" />
      </Row>
      <Row label="Tile, abbreviated">
        <Money amount={12408.37} abbreviate /> · <Money amount={1250000} abbreviate />
      </Row>
      <Sub>Dates</Sub>
      {days.map((d) => (
        <Row key={d} label={dayHeader(d, today)}>
          {entryDate(d, today)} · {entryDate(d, today, { short: true })}
        </Row>
      ))}
    </Section>
  )
}

function DialogsSection() {
  const [open, setOpen] = useState(false)
  const [screen, setScreen] = useState(false)
  const toast = useToast()

  return (
    <Section
      id="dialogs"
      title="Dialogs and toasts"
      note="Dialogs are 480px and 96px from the top on desktop, bottom sheets on phone. The title and × stay put while the body scrolls; drag the sheet's header down to close. Toasts confirm with one sentence and always offer Undo, instead of asking first."
    >
      <div className="flex flex-wrap gap-3">
        <Button variant="secondary" onClick={() => setOpen(true)}>
          Open a dialog
        </Button>
        <Button variant="secondary" onClick={() => toast('Archived Visa', () => {})}>
          Show a toast
        </Button>
        <Button variant="secondary" onClick={() => setScreen(true)}>
          Open a full screen (phone)
        </Button>
      </div>
      <FullScreen
        open={screen}
        title="Transaction"
        onCancel={() => setScreen(false)}
        action={
          <Button variant="quiet" onClick={() => setScreen(false)}>
            Save
          </Button>
        }
      >
        <div className="flex flex-col gap-4">
          <Field label="Payee">
            <Input defaultValue="Blue Bottle Coffee" />
          </Field>
          <p className="text-caption text-text-muted">Phone screens that change one thing, such as a transaction: Cancel on the left, Save on the right, only the body scrolls.</p>
        </div>
      </FullScreen>
      <Dialog open={open} onClose={() => setOpen(false)} title="Add account">
        <div className="flex flex-col gap-4">
          <Field label="Name">
            <Input data-autofocus placeholder="Checking" />
          </Field>
          {['Institution', 'Last 4 digits', 'Opening balance', 'Opened', 'Notes'].map((l) => (
            <Field key={l} label={l}>
              <Input />
            </Field>
          ))}
          <div className="hidden justify-end gap-3 border-t border-divider pt-4 md:flex">
            <Button variant="secondary" onClick={() => setOpen(false)}>
              Cancel
            </Button>
            <Button
              onClick={() => {
                setOpen(false)
                toast('Added Checking', () => {})
              }}
            >
              Add account
            </Button>
          </div>
          <Button size="large" className="md:hidden" onClick={() => setOpen(false)}>
            Add account
          </Button>
        </div>
      </Dialog>
    </Section>
  )
}

function FeedbackSection() {
  const [busy, setBusy] = useState(false)
  const retry = () => {
    setBusy(true)
    setTimeout(() => setBusy(false), 1200)
  }

  return (
    <Section
      id="feedback"
      title="Loading, empty, errors"
      note="Skeletons in the shape of what is coming, never a spinner or a blank screen. A section that fails says so and offers Try again for just that section. Errors never lose what was typed."
    >
      <div className="grid gap-5 md:grid-cols-2">
        <Labelled label="Loading · Skeleton and SkeletonRow" stretch>
          <div className="flex flex-col gap-2 rounded-lg border border-border">
            <div className="flex flex-col gap-2 p-4 pb-0">
              <Skeleton className="h-3.5 w-28" />
              <Skeleton className="h-8 w-40" />
            </div>
            <SkeletonRow />
            <SkeletonRow />
          </div>
        </Labelled>
        <Labelled label="Failed to load · LoadError" stretch>
          <div className="rounded-lg border border-border p-4">
            <LoadError busy={busy} onRetry={retry} />
          </div>
        </Labelled>
        <Labelled label="Empty · what this is for, plus one action" stretch>
          <div className="flex flex-col items-start gap-3 rounded-lg border border-border p-5">
            <span className="text-heading font-semibold">No transactions yet</span>
            <span className="text-body text-text-muted">Everything you spend and receive shows up here.</span>
            <Button>Add transaction</Button>
          </div>
        </Labelled>
        <Labelled label="Form error · under the field, in warning" stretch>
          <div className="flex flex-col gap-2 rounded-lg border border-border p-4">
            <Field label="Last 4 digits" error="Use exactly 4 digits">
              <Input defaultValue="44" aria-invalid />
            </Field>
            <p role="alert" className="text-caption text-warning">
              Couldn't save. Your entry is still here.
            </p>
          </div>
        </Labelled>
      </div>
    </Section>
  )
}

function PatternsSection() {
  const [saving, setSaving] = useState(true)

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
        <Labelled label="Inbox badge · the number waiting, on the Inbox place in the sidebar and tab bar">
          <span className={NAV_BADGE}>12</span>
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
    transferGroupId: null, transferAccountId: null, lines: categoryId ? [{ categoryId, amount }] : [], ...extra,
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

function Swatches({ colors }: { colors: readonly (readonly [string, string])[] }) {
  return (
    <div className="grid grid-cols-2 gap-3 sm:grid-cols-3 md:grid-cols-5">
      {colors.map(([name, use]) => (
        <div key={name} className="flex flex-col gap-1">
          <div className="h-12 rounded-md border border-border" style={{ background: `var(--color-${name})` }} />
          <code className="text-label font-semibold">{name}</code>
          <span className="text-caption text-text-muted">{use}</span>
        </div>
      ))}
    </div>
  )
}

function Section({ id, title, note, children }: { id: string; title: string; note?: string; children: ReactNode }) {
  return (
    <section id={id} className="flex scroll-mt-4 flex-col gap-3 rounded-lg border border-border bg-surface p-5">
      <div className="flex flex-col gap-1">
        <h2 className="text-heading font-semibold">{title}</h2>
        {note && <p className="max-w-150 text-caption text-text-muted">{note}</p>}
      </div>
      {children}
    </section>
  )
}

function Sub({ children }: { children: ReactNode }) {
  return <h3 className="pt-2 text-label font-semibold text-text-secondary">{children}</h3>
}

function Labelled({ label, stretch = false, children }: { label: string; stretch?: boolean; children: ReactNode }) {
  return (
    <div className={'flex flex-col gap-1.5 ' + (stretch ? '' : 'items-center')}>
      {stretch && <span className="text-caption text-text-muted">{label}</span>}
      {children}
      {!stretch && <span className="text-caption text-text-muted">{label}</span>}
    </div>
  )
}

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-0.5 border-b border-divider py-2 last:border-0 md:flex-row md:items-baseline md:justify-between md:gap-4">
      <span className="text-text-muted">{label}</span>
      <span className="md:text-right">{children}</span>
    </div>
  )
}
