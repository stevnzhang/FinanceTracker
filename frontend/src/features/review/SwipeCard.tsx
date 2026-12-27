import { useRef, useState, type PointerEvent, type ReactNode } from 'react'
import { Button } from '../../design/Button'

// How far a card travels before letting go acts
const ACT_AT_PX = 90
// Moving less than this is still a tap on what is inside
const TAP_SLOP_PX = 6
// Matches --duration-base: the card flies off, then the next one takes its place
const LEAVE_MS = 200

export const CARD = 'flex min-h-80 flex-col items-center justify-center gap-2 rounded-xl border p-5 text-center'

type SwipeCardProps = {
  /** The next card, already in place as the top one leaves */
  behind?: ReactNode
  onRight: () => void
  onLeft: () => void
  children: ReactNode
}

/** Phone: one transaction on a card; swipe right for Reviewed, left for Skip, or use the buttons under it. Give it a key per transaction */
export function SwipeCard({ behind, onRight, onLeft, children }: SwipeCardProps) {
  const [moved, setMoved] = useState(0)
  const [leaving, setLeaving] = useState<'left' | 'right' | null>(null)
  // Kept here too, as a quick release can come before the state has updated
  const start = useRef<{ x: number; dx: number } | null>(null)

  const leave = (way: 'left' | 'right') => {
    if (leaving) return
    setLeaving(way)
    setTimeout(way === 'right' ? onRight : onLeft, LEAVE_MS)
  }
  const move = (e: PointerEvent<HTMLDivElement>) => {
    const s = start.current
    if (!s) return
    s.dx = e.clientX - s.x
    // Only a real drag takes the pointer, so a tap still reaches the category button
    if (Math.abs(s.dx) > TAP_SLOP_PX && !e.currentTarget.hasPointerCapture(e.pointerId)) e.currentTarget.setPointerCapture(e.pointerId)
    if (e.currentTarget.hasPointerCapture(e.pointerId)) setMoved(s.dx)
  }
  const release = () => {
    const dx = start.current?.dx ?? 0
    start.current = null
    setMoved(0)
    if (Math.abs(dx) > ACT_AT_PX) leave(dx > 0 ? 'right' : 'left')
  }

  const past = Math.abs(moved) > ACT_AT_PX
  const transform = leaving ? `translateX(${leaving === 'right' ? 120 : -120}%) rotate(${leaving === 'right' ? 12 : -12}deg)` : `translateX(${moved}px) rotate(${moved / 24}deg)`
  return (
    <>
      <div className="relative -mx-4 overflow-x-clip px-4 pb-3">
        {behind && (
          <div aria-hidden="true" inert className={CARD + ' absolute inset-x-8 top-4 bottom-0 overflow-hidden border-border bg-surface'}>
            {behind}
          </div>
        )}
        <div
          className={
            CARD +
            ' relative cursor-grab touch-none shadow-lifted select-none ' +
            (past && moved > 0 ? 'border-accent bg-accent-tint ' : past ? 'border-warning bg-warning-tint ' : 'border-border bg-surface ') +
            (moved === 0 ? 'transition-transform duration-(--duration-base) ease-out' : '')
          }
          style={{ transform }}
          onPointerDown={(e) => {
            if (!leaving) start.current = { x: e.clientX, dx: 0 }
          }}
          onPointerMove={move}
          onPointerUp={release}
          onPointerCancel={() => {
            start.current = null
            setMoved(0)
          }}
        >
          {Math.abs(moved) > ACT_AT_PX / 3 && (
            <span className={'absolute top-4 text-heading font-semibold ' + (moved > 0 ? 'left-5 text-accent' : 'right-5 text-warning')}>
              {moved > 0 ? 'Reviewed' : 'Skip'}
            </span>
          )}
          {children}
        </div>
      </div>
      <div className="flex gap-2">
        <Button variant="secondary" className="flex-1" disabled={leaving !== null} onClick={() => leave('left')}>
          Skip
        </Button>
        <Button className="flex-1" disabled={leaving !== null} onClick={() => leave('right')}>
          Reviewed
        </Button>
      </div>
    </>
  )
}
