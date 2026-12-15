import type { ReactNode } from 'react'
import { useQuery } from '@tanstack/react-query'
import { api } from '../app/apiClient'
import { Button } from './Button'
import { CategoryIcon } from './CategoryIcon'
import { Icon } from './Icon'
import { ICON_NAMES } from './icons'
import { Money } from './Money'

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
    </main>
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
