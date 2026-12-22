/** An amount against the usual: green up to the usual, marked by a line, and orange for what goes past it */
export function UsualBar({ amount, usual }: { amount: number; usual: number }) {
  const spent = Math.max(0, amount)
  const mark = Math.max(0, usual)
  const whole = Math.max(spent, mark)
  const part = (value: number) => `${whole > 0 ? (value / whole) * 100 : 0}%`

  return (
    <span aria-hidden="true" className="relative flex h-3 w-full items-center">
      <span className="flex h-1.5 w-full overflow-hidden rounded-full bg-surface-subtle">
        <span className="bg-accent-chart" style={{ width: part(Math.min(spent, mark)) }} />
        <span className="bg-warning/70" style={{ width: part(Math.max(0, spent - mark)) }} />
      </span>
      {mark > 0 && <span className="absolute inset-y-0 w-0.5 -translate-x-full rounded-full bg-chart-today" style={{ left: part(mark) }} />}
    </span>
  )
}
