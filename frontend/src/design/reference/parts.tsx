import type { ReactNode } from 'react'

export function Swatches({ colors }: { colors: readonly (readonly [string, string])[] }) {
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

export function Section({ id, title, note, children }: { id: string; title: string; note?: string; children: ReactNode }) {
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

export function Sub({ children }: { children: ReactNode }) {
  return <h3 className="pt-2 text-label font-semibold text-text-secondary">{children}</h3>
}

export function Labelled({ label, stretch = false, children }: { label: string; stretch?: boolean; children: ReactNode }) {
  return (
    <div className={'flex flex-col gap-1.5 ' + (stretch ? '' : 'items-center')}>
      {stretch && <span className="text-caption text-text-muted">{label}</span>}
      {children}
      {!stretch && <span className="text-caption text-text-muted">{label}</span>}
    </div>
  )
}

export function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-0.5 border-b border-divider py-2 last:border-0 md:flex-row md:items-baseline md:justify-between md:gap-4">
      <span className="text-text-muted">{label}</span>
      <span className="md:text-right">{children}</span>
    </div>
  )
}
