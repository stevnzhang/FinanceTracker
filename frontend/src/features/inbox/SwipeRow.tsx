import { useEffect, useRef, useState, type PointerEvent, type ReactNode } from 'react'
import { Icon } from '../../design/Icon'

// How far a row is dragged left before letting go confirms it, and the furthest it follows
const CONFIRM_AT_PX = 100
const FOLLOW_UP_TO_PX = 320
// Moving less than this is still a tap
const TAP_SLOP_PX = 6
// Matches --duration-base: the row slides out, then the gap closes, then it is confirmed
const LEAVE_MS = 200

type SwipeRowProps = {
  label: string
  onOpen: () => void
  onConfirm: () => void
  children: ReactNode
}

/** A phone list row that opens with a tap and confirms when swiped left, a green Confirm showing behind it */
export function SwipeRow({ label, onOpen, onConfirm, children }: SwipeRowProps) {
  const [dx, setDx] = useState(0)
  const [dragging, setDragging] = useState(false)
  const [phase, setPhase] = useState<'idle' | 'out' | 'closing'>('idle')
  const start = useRef<{ x: number; moved: boolean } | null>(null)
  const swiped = useRef(false)
  const confirmRef = useRef(onConfirm)
  useEffect(() => {
    confirmRef.current = onConfirm
  })

  useEffect(() => {
    if (phase === 'idle') return
    const timer = setTimeout(() => (phase === 'out' ? setPhase('closing') : confirmRef.current()), LEAVE_MS)
    return () => clearTimeout(timer)
  }, [phase])

  const down = (e: PointerEvent<HTMLButtonElement>) => {
    if (phase !== 'idle') return
    swiped.current = false
    start.current = { x: e.clientX, moved: false }
    e.currentTarget.setPointerCapture(e.pointerId)
  }
  const move = (e: PointerEvent<HTMLButtonElement>) => {
    const s = start.current
    if (!s) return
    const next = Math.max(-FOLLOW_UP_TO_PX, Math.min(0, e.clientX - s.x))
    if (Math.abs(next) > TAP_SLOP_PX) s.moved = true
    if (s.moved) {
      setDragging(true)
      setDx(next)
    }
  }
  const up = (confirm: boolean) => {
    const s = start.current
    start.current = null
    if (!s) return
    // The click that follows a swipe must not also open the row
    swiped.current = s.moved
    setDragging(false)
    if (confirm && dx < -CONFIRM_AT_PX) setPhase('out')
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
          style={{ opacity: phase === 'idle' ? Math.min(1, -dx / CONFIRM_AT_PX) : 1 }}
          className="absolute inset-0 flex items-center justify-end gap-1.5 bg-accent pr-5 text-body font-semibold text-on-accent"
        >
          <Icon name="check" size={18} />
          Confirm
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
            'relative flex min-h-17 w-full cursor-pointer touch-pan-y items-center gap-3 bg-surface px-3.5 py-2.5 text-left select-none ' +
            (dragging ? '' : 'transition-transform duration-(--duration-base) ease-out')
          }
        >
          {children}
        </button>
      </div>
    </div>
  )
}
