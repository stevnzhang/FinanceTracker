/** How much of a whole something is, as a thin bar; share is a fraction, and anything outside 0 to 1 is kept inside the bar */
export function ShareBar({ share, className }: { share: number; className?: string }) {
  return (
    <span aria-hidden="true" className={`block h-1.5 w-full overflow-hidden rounded-full bg-surface-subtle ${className ?? ''}`}>
      <span className="block h-full rounded-full bg-accent-chart" style={{ width: `${Math.min(1, Math.max(0, share)) * 100}%` }} />
    </span>
  )
}
