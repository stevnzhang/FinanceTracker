import type { ReactNode } from 'react'

type TabsProps<T extends string> = {
  label: string
  tabs: { value: NoInfer<T>; label: ReactNode }[]
  value: T
  onChange: (value: NoInfer<T>) => void
}

/** Segmented on phones and underlined on desktop; the panel below is the caller's */
export function Tabs<T extends string>({ label, tabs, value, onChange }: TabsProps<T>) {
  return (
    <div
      role="tablist"
      aria-label={label}
      className="grid auto-cols-fr grid-flow-col rounded-lg bg-segment-track p-1 md:flex md:gap-6 md:rounded-none md:border-b md:border-border-control md:bg-transparent md:p-0"
    >
      {tabs.map((t) => {
        const on = t.value === value
        return (
          <button
            key={t.value}
            type="button"
            role="tab"
            aria-selected={on}
            onClick={() => onChange(t.value)}
            className={
              'h-9 cursor-pointer rounded-md text-body md:-mb-px md:h-10 md:rounded-none md:border-b-2 md:shadow-none ' +
              (on
                ? 'bg-surface font-semibold text-text shadow-segment md:border-accent md:bg-transparent md:text-accent-strong'
                : 'text-text-muted md:border-transparent')
            }
          >
            {t.label}
          </button>
        )
      })}
    </div>
  )
}
