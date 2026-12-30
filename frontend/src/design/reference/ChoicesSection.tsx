import { useToday } from '../../features/ledger/useLedger'
import { ColorSwatches } from '../../features/tags/ColorSwatches'
import { TagChip, TagDot } from '../../features/tags/TagChip'
import { Button } from '../Button'
import { CategoryIcon } from '../CategoryIcon'
import { Checkbox } from '../Checkbox'
import { Switch } from '../Switch'
import { DatePicker } from '../DatePicker'
import { entryDate } from '../dates'
import { FilterChip } from '../FilterChip'
import { FilterPill } from '../FilterPill'
import { Icon } from '../Icon'
import { DROPDOWN_BUTTON, MenuOption } from '../Menu'
import { Picker } from '../Picker'
import { SegmentedControl } from '../SegmentedControl'
import { SortHeader } from '../SortHeader'
import { Tabs } from '../Tabs'
import { Section, Labelled } from './parts'
import { useState } from 'react'

export function ChoicesSection() {
  const today = useToday()
  const [kind, setKind] = useState<'out' | 'in' | 'move'>('out')
  const [tab, setTab] = useState<'activity' | 'settings'>('activity')
  const [account, setAccount] = useState<'chk' | 'visa'>('chk')
  const [day, setDay] = useState(today)
  const [color, setColor] = useState(1)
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
        <Labelled label="TagChip and TagDot · a tag in a form row and in a list; TagPicker ticks any number of them">
          <div className="flex flex-wrap items-center gap-2">
            <TagChip name="Trip" color={1} />
            <TagChip name="Birthday" color={5} onRemove={() => {}} />
            <TagDot color={3} />
          </div>
        </Labelled>
        <Labelled label="ColorSwatches · the sixteen tag colors" stretch>
          <ColorSwatches value={color} onChange={setColor} />
        </Labelled>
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
        <Labelled label="Switch · at the end of a row" stretch>
          <label className="flex cursor-pointer items-center justify-between gap-3">
            Reviewed
            <Switch checked={on} onChange={setOn} />
          </label>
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
