import { useState, type ReactNode } from 'react'

export type Bar = {
  key: string
  /** Under the bar, such as "Jan" */
  label: string
  amount: number
  /** Read out in place of the bar, with its amount */
  name: string
  /** A solid line across this bar alone, such as the usual by today */
  mark?: number | null
}

type BarChartProps = {
  bars: Bar[]
  selected: string
  /** A dashed line across the whole chart, such as the usual month */
  line: number | null
  onPick: (key: string) => void
  /** Desktop: a card beside a bar while it is hovered or focused */
  preview?: (key: string) => ReactNode
}

/** The chart always has this many places, so a few months don't turn into a few huge bars */
const PLACES = 6

/** Up to six bars, newest at the right; a press anywhere in a bar's column picks it, so a short bar is as easy to hit as a tall one */
export function BarChart({ bars, selected, line, onPick, preview }: BarChartProps) {
  const [hovered, setHovered] = useState<string | null>(null)
  const top = Math.max(...bars.flatMap((b) => [b.amount, b.mark ?? 0]), line ?? 0)
  // Money coming back can take an amount below zero, which shows as no bar
  const height = (amount: number) => `${top > 0 ? Math.max(0, (amount / top) * 100) : 0}%`
  const empty = Array.from({ length: PLACES - bars.length }, (_, i) => <span key={i} className="flex-1" />)

  return (
    <div className="flex flex-col gap-2">
      <div className="relative flex h-30 gap-3 border-b border-border md:h-58 md:gap-5.5">
        {line !== null && line > 0 && (
          <span aria-hidden="true" className="absolute inset-x-0 border-t border-dashed border-chart-usual" style={{ bottom: height(line) }} />
        )}
        {empty}
        {bars.map((b, i) => (
          <div key={b.key} className="relative flex-1">
            {/* Safari 18 doesn't stretch what is inside a button, so the bar sets its own width */}
            <button
              type="button"
              aria-label={b.name}
              aria-pressed={b.key === selected}
              onClick={() => onPick(b.key)}
              onMouseEnter={() => setHovered(b.key)}
              onMouseLeave={() => setHovered(null)}
              onFocus={() => setHovered(b.key)}
              onBlur={() => setHovered(null)}
              className="group flex size-full cursor-pointer flex-col justify-end"
            >
              <span
                className={
                  'block w-full rounded-t-sm transition-colors ' + (b.key === selected ? 'bg-accent-chart' : 'bg-accent-soft group-hover:bg-accent-chart/45')
                }
                style={{ height: height(b.amount) }}
              />
            </button>
            {b.mark != null && b.mark > 0 && (
              <span
                aria-hidden="true"
                className="pointer-events-none absolute -inset-x-1 h-0.5 translate-y-1/2 rounded-full bg-chart-today"
                style={{ bottom: height(b.mark) }}
              />
            )}
            {preview && hovered === b.key && (
              <div
                aria-hidden="true"
                className={
                  'pointer-events-none absolute bottom-3 z-10 w-64 rounded-lg border border-border bg-surface px-4 py-3.5 shadow-popover ' +
                  (empty.length + i < PLACES / 2 ? 'left-full ml-2' : 'right-full mr-2')
                }
              >
                {preview(b.key)}
              </div>
            )}
          </div>
        ))}
      </div>
      <div aria-hidden="true" className="flex gap-3 text-center text-caption text-text-muted md:gap-5.5">
        {empty}
        {bars.map((b) => (
          <span key={b.key} className={'flex-1 ' + (b.key === selected ? 'font-semibold text-text' : '')}>
            {b.label}
          </span>
        ))}
      </div>
    </div>
  )
}
