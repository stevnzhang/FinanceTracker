import { useState, type ReactNode } from 'react'
import { useQuery } from '@tanstack/react-query'
import { api } from '../app/apiClient'
import { amountValue } from './amount'
import { AmountInput } from './AmountInput'
import { Button } from './Button'
import { CategoryIcon } from './CategoryIcon'
import { addDays, dayHeader, entryDate } from './dates'
import { Dialog } from './Dialog'
import { Icon } from './Icon'
import { Field, Input, Select } from './Input'
import { ICON_NAMES } from './icons'
import { Money } from './Money'
import { SegmentedControl } from './SegmentedControl'
import { ToastHost } from './Toast'
import { useToast } from './useToast'
import { useToday } from '../features/ledger/useLedger'

// Hidden reference at /design showing every token and component; sample amounts are made up

const COLORS = [
  'bg', 'surface', 'surface-subtle', 'surface-hover', 'segment-track', 'border', 'border-control', 'divider',
  'text', 'text-secondary', 'text-muted', 'text-faint', 'chevron',
  'accent', 'accent-strong', 'accent-tint', 'accent-chart', 'accent-soft', 'icon-circle',
  'transfer', 'transfer-ink', 'warning', 'danger', 'chart-usual', 'chart-today', 'toast', 'toast-action',
]
const TYPE = ['hero', 'figure', 'title', 'heading', 'body', 'label', 'caption', 'micro'] as const
const TYPE_CLASS: Record<(typeof TYPE)[number], string> = {
  hero: 'text-hero font-bold', figure: 'text-figure font-bold', title: 'text-title font-semibold',
  heading: 'text-heading font-semibold', body: 'text-body', label: 'text-label font-medium',
  caption: 'text-caption', micro: 'text-micro font-semibold',
}

export function DesignPage() {
  const health = useQuery({
    queryKey: ['health'],
    queryFn: async () => (await api.GET('/api/health')).data?.status ?? 'unavailable',
  })

  return (
    <main className="mx-auto flex max-w-content flex-col gap-5 p-4 md:px-9 md:py-7">
      <div className="flex items-baseline justify-between gap-4">
        <h1 className="text-title font-semibold">Design reference</h1>
        <span className="text-caption text-text-muted">
          API: {health.isPending ? 'checking…' : health.isError ? 'unreachable' : health.data}
        </span>
      </div>

      <Card title="Colors">
        <div className="grid grid-cols-2 gap-3 sm:grid-cols-4 md:grid-cols-6">
          {COLORS.map((c) => (
            <div key={c} className="flex flex-col gap-1">
              <div className="h-12 rounded-md border border-border" style={{ background: `var(--color-${c})` }} />
              <code className="text-caption text-text-muted">{c}</code>
            </div>
          ))}
        </div>
      </Card>

      <Card title="Type">
        {TYPE.map((t) => (
          <div key={t} className="flex items-baseline gap-4 border-b border-divider py-1.5 last:border-0">
            <code className="w-20 shrink-0 text-caption text-text-muted">{t}</code>
            <span className={TYPE_CLASS[t]}>Flexible spending $1,981.90</span>
          </div>
        ))}
      </Card>

      <Card title="Button">
        <div className="flex flex-wrap gap-3">
          <Button>Save</Button>
          <Button disabled>Save</Button>
          <Button variant="secondary">Cancel</Button>
          <Button variant="secondary" disabled>Cancel</Button>
          <Button variant="quiet">All categories ›</Button>
        </div>
      </Card>

      <FormsCard />
      <DialogCard />
      <DatesCard />

      <Card title="Money">
        <Row label="Out">
          <Money amount={-42.5} />
        </Row>
        <Row label="In, signed">
          <Money amount={3000} signed />
        </Row>
        <Row label="Transfer">
          <Money amount={-500} signed transfer />
        </Row>
        <Row label="Balance">
          <Money amount={12408.37} className="text-figure font-bold" />
        </Row>
        <Row label="Tile, abbreviated">
          <Money amount={12408.37} abbreviate /> · <Money amount={1250000} abbreviate /> · <Money amount={842.1} abbreviate />
        </Row>
        <Row label="Zero">
          <Money amount={0} signed />
        </Row>
      </Card>

      <Card title="CategoryIcon">
        <div className="flex flex-wrap items-center gap-3">
          <CategoryIcon icon="groceries" />
          <CategoryIcon icon="paycheck" kind="income" />
          <CategoryIcon icon="misc" kind="transfer" />
          <CategoryIcon icon="restaurants" size="grid" />
          <CategoryIcon icon="restaurants" size="picker" />
          <CategoryIcon icon="restaurants" size="picker" selected />
        </div>
      </Card>

      <Card title="Icons">
        <div className="grid grid-cols-4 gap-3 sm:grid-cols-6 md:grid-cols-8">
          {ICON_NAMES.map((n) => (
            <div key={n} className="flex flex-col items-center gap-1 text-text-secondary">
              <Icon name={n} />
              <code className="text-micro text-text-muted">{n}</code>
            </div>
          ))}
        </div>
      </Card>
      <ToastHost />
    </main>
  )
}

function FormsCard() {
  const [direction, setDirection] = useState<'out' | 'in' | 'transfer'>('out')
  const [amount, setAmount] = useState('')
  const value = amountValue(amount)

  return (
    <Card title="Forms">
      <div className="grid gap-4 md:grid-cols-2">
        <SegmentedControl
          label="Money direction"
          options={[
            { value: 'out', label: 'Spent' },
            { value: 'in', label: 'Received' },
            { value: 'transfer', label: 'Transfer' },
          ]}
          value={direction}
          onChange={setDirection}
        />
        <AmountInput
          aria-label="Amount"
          sign={direction === 'out' ? '−' : direction === 'in' ? '+' : ''}
          value={amount}
          onChange={setAmount}
        />
        <Field label="Payee" hint="Filled from Uber">
          <Input placeholder="Who was it?" />
        </Field>
        <Field label="Account type">
          <Select defaultValue="Checking">
            <option>Checking</option>
            <option>Credit card</option>
            <option>Cash</option>
          </Select>
        </Field>
        <Field label="Name" error="That name is already in use">
          <Input defaultValue="Checking" />
        </Field>
        <Field label="Disabled">
          <Input disabled value="Opening balance is set on the account" />
        </Field>
      </div>
      <Row label="Typed amount sent to the API">{value === null ? 'nothing yet' : <Money amount={value} />}</Row>
    </Card>
  )
}

function DialogCard() {
  const [open, setOpen] = useState(false)
  const toast = useToast()

  return (
    <Card title="Dialog and Toast">
      <div className="flex flex-wrap gap-3">
        <Button variant="secondary" onClick={() => setOpen(true)}>
          Open dialog
        </Button>
        <Button variant="secondary" onClick={() => toast('Deleted Blue Bottle Coffee', () => {})}>
          Show toast with Undo
        </Button>
      </div>
      <Dialog open={open} onClose={() => setOpen(false)} title="Add transaction">
        <p className="text-text-muted">A bottom sheet on phones. Esc, × or a tap outside closes it.</p>
        <div className="flex justify-between border-t border-divider pt-4">
          <Button variant="secondary" onClick={() => toast('Added Blue Bottle Coffee −$6.50 · ready for the next one', () => {})}>
            Save &amp; add another
          </Button>
          <Button
            onClick={() => {
              setOpen(false)
              toast('Added Blue Bottle Coffee −$6.50', () => {})
            }}
          >
            Save
          </Button>
        </div>
      </Dialog>
    </Card>
  )
}

function DatesCard() {
  const today = useToday()
  const days = [today, addDays(today, -1), addDays(today, -3), `${Number(today.slice(0, 4)) - 1}-12-28`]

  return (
    <Card title="Dates">
      <Row label="Today in the configured time zone">{today}</Row>
      {days.map((d) => (
        <Row key={d} label={dayHeader(d, today)}>
          {dayHeader(d, today, { short: true })} · {entryDate(d, today)} · {entryDate(d, today, { short: true })}
        </Row>
      ))}
    </Card>
  )
}

function Card({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="flex flex-col gap-3 rounded-lg border border-border bg-surface p-5">
      <h2 className="text-heading font-semibold">{title}</h2>
      {children}
    </section>
  )
}

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex items-baseline justify-between border-b border-divider py-1.5 last:border-0">
      <span className="text-text-muted">{label}</span>
      <span>{children}</span>
    </div>
  )
}
