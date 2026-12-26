/** An amount against the usual, or a limit: green up to it, marked by a line, and orange (or the colour given) for what goes past it */
export function UsualBar({ amount, usual, past = 'bg-warning/70' }: { amount: number; usual: number; past?: string }) {
  const spent = Math.max(0, amount)
  const mark = Math.max(0, usual)
  const whole = Math.max(spent, mark)
  const part = (value: number) => `${whole > 0 ? (value / whole) * 100 : 0}%`

  return (
    <span aria-hidden="true" className="relative flex h-3 w-full items-center">
      <span className="flex h-1.5 w-full overflow-hidden rounded-full bg-surface-subtle">
        <span className="bg-accent-chart" style={{ width: part(Math.min(spent, mark)) }} />
        <span className={past} style={{ width: part(Math.max(0, spent - mark)) }} />
      </span>
      {mark > 0 && <span className="absolute inset-y-0 w-0.5 -translate-x-full rounded-full bg-chart-today" style={{ left: part(mark) }} />}
    </span>
  )
}
