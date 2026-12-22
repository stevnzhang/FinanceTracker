import { useEffect, useRef, useState, type PointerEvent, type ReactNode } from 'react'
import { Icon } from './Icon'

// How far a row is dragged left before letting go acts on it, and the furthest it follows
const ACT_AT_PX = 100
const FOLLOW_UP_TO_PX = 320
// Moving less than this is still a tap
const TAP_SLOP_PX = 6
// Matches --duration-base: the row slides out, then the gap closes, then the action runs
const LEAVE_MS = 200

// What shows behind the row: green confirms, orange archives, red deletes
const TONES = { accent: 'bg-accent', warning: 'bg-warning', danger: 'bg-danger' }

type SwipeRowProps = {
  label: string
  /** The word behind the row, such as Confirm */
  action: string
  tone: keyof typeof TONES
  /** The row's least height */
  height?: string
  onOpen: () => void
  /** Resolves to false when it failed, which brings the row back */
  onSwipe: () => void | Promise<boolean>
  children: ReactNode
}

/** A phone list row that opens with a tap and acts when swiped left, the action showing behind it */
export function SwipeRow({ label, action, tone, height = 'min-h-17', onOpen, onSwipe, children }: SwipeRowProps) {
  const [dx, setDx] = useState(0)
  const [dragging, setDragging] = useState(false)
  const [phase, setPhase] = useState<'idle' | 'out' | 'closing'>('idle')
  // The distance is kept here too, as a quick release can come before dx has updated
  const start = useRef<{ x: number; dx: number; moved: boolean } | null>(null)
  const swiped = useRef(false)
  const swipeRef = useRef(onSwipe)
  useEffect(() => {
    swipeRef.current = onSwipe
  })

  useEffect(() => {
    if (phase === 'idle') return
    const act = async () => {
      if ((await swipeRef.current()) !== false) return
      setPhase('idle')
      setDx(0)
    }
    const timer = setTimeout(() => (phase === 'out' ? setPhase('closing') : void act()), LEAVE_MS)
    return () => clearTimeout(timer)
  }, [phase])

  const down = (e: PointerEvent<HTMLButtonElement>) => {
    if (phase !== 'idle') return
    swiped.current = false
    start.current = { x: e.clientX, dx: 0, moved: false }
    e.currentTarget.setPointerCapture(e.pointerId)
  }
  const move = (e: PointerEvent<HTMLButtonElement>) => {
    const s = start.current
    if (!s) return
    const next = Math.max(-FOLLOW_UP_TO_PX, Math.min(0, e.clientX - s.x))
    if (Math.abs(next) > TAP_SLOP_PX) s.moved = true
    s.dx = next
    if (s.moved) {
      setDragging(true)
      setDx(next)
    }
  }
  const up = (released: boolean) => {
    const s = start.current
    start.current = null
    if (!s) return
    // The click that follows a swipe must not also open the row
    swiped.current = s.moved
    setDragging(false)
    if (released && s.dx < -ACT_AT_PX) setPhase('out')
    else setDx(0)
  }

  return (
    <div
      style={{ gridTemplateRows: phase === 'closing' ? '0fr' : '1fr' }}
      className={
        'grid border-b transition-[grid-template-rows] duration-(--duration-base) last:border-0 ' +
        (phase === 'closing' ? 'border-transparent' : 'border-divider')
      }
    >
      <div className="relative min-h-0 overflow-hidden">
        <div
          aria-hidden="true"
          style={{ opacity: phase === 'idle' ? Math.min(1, -dx / ACT_AT_PX) : 1 }}
          className={'absolute inset-0 flex items-center justify-end gap-1.5 pr-5 text-body font-semibold text-on-accent ' + TONES[tone]}
        >
          {tone === 'accent' && <Icon name="check" size={18} />}
          {action}
        </div>
        <button
          type="button"
          aria-label={label}
          onClick={() => {
            if (swiped.current) swiped.current = false
            else onOpen()
          }}
          onPointerDown={down}
          onPointerMove={move}
          onPointerUp={() => up(true)}
          onPointerCancel={() => up(false)}
          style={{ transform: phase === 'idle' ? `translateX(${dx}px)` : 'translateX(-100%)' }}
          className={
            `relative flex ${height} w-full cursor-pointer touch-pan-y items-center gap-3 bg-surface px-3.5 py-2.5 text-left select-none ` +
            (dragging ? '' : 'transition-transform duration-(--duration-base) ease-out')
          }
        >
          {children}
        </button>
      </div>
    </div>
  )
}
