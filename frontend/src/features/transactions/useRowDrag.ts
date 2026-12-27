import { useEffect, useRef, useState, type KeyboardEvent as ReactKeyboardEvent, type MouseEvent as ReactMouseEvent, type PointerEvent as ReactPointerEvent } from 'react'
import type { components } from '../../api/schema'
import { rowKey } from './useTransactions'

export type MoveBody = components['schemas']['MoveTransactionRequest']
/** What can be dragged: a transaction, or an account in a list of a single "day" */
export type Movable = { id: string; date: string; transferGroupId?: string | null; bankName?: string | null }
export type DragDay<T extends Movable> = { date: string; items: T[] }

/** Where a dragged row would land: on a day, just before a shown row, or after the day's last shown row */
export type DropTarget = { date: string; before: string | null }

type Pointer = { y: number; offset: number; left: number; width: number }
type Drag<T extends Movable> = { t: T; key: string; from: DropTarget; target: DropTarget; pointer: Pointer | null }

/**
 * A day's rows while dragging: a slot (or, from the keyboard, the row itself) shows where it lands.
 * A row held by a finger stays in the page, hidden, because touch events stop reaching the page once their row is gone
 */
export type DragEntry<T extends Movable> = { kind: 'row'; t: T; hidden?: boolean } | { kind: 'slot' } | { kind: 'lifted'; t: T }

const HOLD_MS = 400
const SLOP = 8
const EDGE = 64
const MAX_STEP = 18

const same = (a: DropTarget, b: DropTarget) => a.date === b.date && a.before === b.before

function originOf<T extends Movable>(days: DragDay<T>[], t: T): DropTarget {
  const items = days.find((d) => d.date === t.date)?.items ?? []
  const next = items[items.findIndex((x) => rowKey(x) === rowKey(t)) + 1]
  return { date: t.date, before: next ? rowKey(next) : null }
}

/** A connected bank's charge keeps its date, so it moves only within its day */
const canLand = (t: Movable, target: DropTarget) => t.bankName == null || target.date === t.date

/** Every place a row can go, top to bottom */
function places<T extends Movable>(days: DragDay<T>[], key: string): DropTarget[] {
  return days.flatMap((d) => [
    ...d.items.filter((t) => rowKey(t) !== key).map((t) => ({ date: d.date, before: rowKey(t) })),
    { date: d.date, before: null },
  ])
}

/** The move to send: before the row below, after the day's last shown row, or just the day when it shows nothing else */
function moveOf<T extends Movable>(days: DragDay<T>[], drag: Drag<T>): MoveBody | null {
  if (same(drag.target, drag.from)) return null
  const rows = days.find((d) => d.date === drag.target.date)?.items.filter((t) => rowKey(t) !== drag.key)
  if (!rows) return null
  if (drag.target.before) {
    const below = rows.find((t) => rowKey(t) === drag.target.before)
    return below ? { beforeId: below.id, afterId: null } : null
  }
  const last = rows.at(-1)
  return last ? { beforeId: null, afterId: last.id } : { beforeId: null, afterId: null, date: drag.target.date }
}

type Options<T extends Movable> = {
  days: DragDay<T>[]
  onDrop: (t: T, move: MoveBody, date: string) => void
  /** Space at the bottom of the screen the list can't use, such as the phone's tab bar */
  bottomInset?: number
}

/**
 * Drag rows into a new order, even onto another day: by a handle or the keyboard on desktop, by pressing and holding on phones.
 * The page scrolls near the top and bottom edges, and Esc puts the row back
 */
export function useRowDrag<T extends Movable>({ days, onDrop, bottomInset = 0 }: Options<T>) {
  const listRef = useRef<HTMLElement>(null)
  const [drag, setDrag] = useState<Drag<T> | null>(null)
  const latest = useRef({ drag, days, onDrop, bottomInset })
  useEffect(() => {
    latest.current = { drag, days, onDrop, bottomInset }
  })
  const skipClick = useRef(false)
  const holding = useRef(false)
  const refocus = useRef<{ key: string; until: number } | null>(null)

  // The row under a point on screen, from where the rows are drawn now
  const targetAt = (y: number): DropTarget | null => {
    const list = listRef.current
    if (!list) return null
    const groups = Array.from(list.querySelectorAll<HTMLElement>('[data-day]'))
    if (!groups.length) return null
    let group = groups[0]
    for (const g of groups) if (g.getBoundingClientRect().top <= y) group = g
    let before: string | null = null
    for (const row of Array.from(group.querySelectorAll<HTMLElement>('[data-row]'))) {
      const box = row.getBoundingClientRect()
      if (y < box.top + box.height / 2) {
        before = row.dataset.row ?? null
        break
      }
    }
    return { date: group.dataset.day ?? '', before }
  }

  const finish = (drop: boolean) => {
    const current = latest.current.drag
    holding.current = false
    if (!current) return
    setDrag(null)
    if (current.pointer) skipClick.current = true
    else refocus.current = { key: current.key, until: Date.now() + 1000 }
    const move = drop && moveOf(latest.current.days, current)
    if (move) latest.current.onDrop(current.t, move, current.target.date)
  }

  const lift = (t: T, row: HTMLElement, y: number | null) => {
    const box = row.getBoundingClientRect()
    const from = originOf(latest.current.days, t)
    setDrag({ t, key: rowKey(t), from, target: from, pointer: y === null ? null : { y, offset: y - box.top, left: box.left, width: box.width } })
  }

  // While a pointer drags: follow it, scroll near the edges, drop on release
  const pointerDrag = !!drag?.pointer
  useEffect(() => {
    if (!pointerDrag) return
    let y = latest.current.drag?.pointer?.y ?? 0
    // Nothing on the page gets selected while a finger or the mouse drags a row
    const root = document.documentElement
    root.classList.add('select-none')
    window.getSelection()?.removeAllRanges()
    const follow = () =>
      setDrag((d) => {
        if (!d?.pointer) return d
        const at = targetAt(y)
        return { ...d, pointer: { ...d.pointer, y }, target: at && canLand(d.t, at) ? at : d.target }
      })
    const move = (e: PointerEvent) => {
      y = e.clientY
      follow()
    }
    const up = () => finish(true)
    const cancel = () => finish(false)
    const key = (e: KeyboardEvent) => {
      if (e.key !== 'Escape') return
      e.preventDefault()
      finish(false)
    }
    let frame = requestAnimationFrame(function scroll() {
      const bottom = window.innerHeight - latest.current.bottomInset
      const push = y < EDGE ? y - EDGE : y > bottom - EDGE ? y - (bottom - EDGE) : 0
      if (push) {
        window.scrollBy(0, Math.round(Math.max(-1, Math.min(1, push / EDGE)) * MAX_STEP))
        follow()
      }
      frame = requestAnimationFrame(scroll)
    })
    window.addEventListener('pointermove', move)
    window.addEventListener('pointerup', up)
    window.addEventListener('pointercancel', cancel)
    window.addEventListener('keydown', key)
    return () => {
      root.classList.remove('select-none')
      cancelAnimationFrame(frame)
      window.removeEventListener('pointermove', move)
      window.removeEventListener('pointerup', up)
      window.removeEventListener('pointercancel', cancel)
      window.removeEventListener('keydown', key)
    }
  }, [pointerDrag])

  // While the keyboard drags: arrows move it a place at a time, Space or Enter drops, Esc puts it back
  const keyDrag = !!drag && !drag.pointer
  useEffect(() => {
    if (!keyDrag) return
    const key = (e: KeyboardEvent) => {
      const current = latest.current.drag
      if (!current) return
      if (e.key === 'ArrowUp' || e.key === 'ArrowDown') {
        e.preventDefault()
        const all = places(latest.current.days, current.key).filter((p) => canLand(current.t, p))
        const next = all[all.findIndex((p) => same(p, current.target)) + (e.key === 'ArrowUp' ? -1 : 1)]
        if (next) setDrag({ ...current, target: next })
      } else if (e.key === ' ' || e.key === 'Enter') {
        e.preventDefault()
        finish(true)
      } else if (e.key === 'Escape' || e.key === 'Tab') {
        e.preventDefault()
        finish(false)
      }
    }
    window.addEventListener('keydown', key, true)
    return () => window.removeEventListener('keydown', key, true)
  }, [keyDrag])

  // Once a row is held, the finger drags it rather than scrolling the page; browsers only honour a listener that was there when the touch began
  useEffect(() => {
    const noScroll = (e: TouchEvent) => {
      if (holding.current) e.preventDefault()
    }
    document.addEventListener('touchmove', noScroll, { passive: false })
    return () => document.removeEventListener('touchmove', noScroll)
  }, [])

  // Keeps the lifted row in view as the keyboard moves it, and gives its handle focus back once dropped
  useEffect(() => {
    if (keyDrag) listRef.current?.querySelector('[data-lifted]')?.scrollIntoView({ block: 'nearest' })
    const back = refocus.current
    if (!back || Date.now() > back.until) return
    const grip = listRef.current?.querySelector<HTMLElement>(`[data-row="${back.key}"] [data-grip]`)
    if (grip && document.activeElement !== grip) grip.focus()
  })

  /** Desktop handle: drag it with the pointer, or press Space or Enter to pick the row up */
  const grip = (t: T) => ({
    onPointerDown: (e: ReactPointerEvent<HTMLElement>) => {
      if (e.button !== 0) return
      e.preventDefault()
      const row = e.currentTarget.closest<HTMLElement>('[data-row]')
      if (row) lift(t, row, e.clientY)
    },
    onKeyDown: (e: ReactKeyboardEvent<HTMLElement>) => {
      if (e.key !== ' ' && e.key !== 'Enter') return
      e.preventDefault()
      const row = e.currentTarget.closest<HTMLElement>('[data-row]')
      if (row) lift(t, row, null)
    },
  })

  /** Phone row: press and hold to pick it up; moving first is a scroll, and a quick tap still opens it */
  const press = (t: T) => ({
    onPointerDown: (e: ReactPointerEvent<HTMLElement>) => {
      skipClick.current = false
      if (e.button !== 0) return
      const row = e.currentTarget
      const start = { x: e.clientX, y: e.clientY }
      let y = e.clientY
      const watch = (m: PointerEvent) => {
        y = m.clientY
        if (Math.hypot(m.clientX - start.x, m.clientY - start.y) > SLOP) end()
      }
      const listen = (on: boolean) => {
        const method = on ? 'addEventListener' : 'removeEventListener'
        window[method]('pointermove', watch as EventListener)
        window[method]('pointerup', end)
        window[method]('pointercancel', end)
      }
      const end = () => {
        clearTimeout(timer)
        listen(false)
      }
      const timer = setTimeout(() => {
        listen(false)
        holding.current = true
        lift(t, row, y)
      }, HOLD_MS)
      listen(true)
    },
    onClickCapture: (e: ReactMouseEvent) => {
      if (!skipClick.current) return
      e.preventDefault()
      e.stopPropagation()
      skipClick.current = false
    },
    onContextMenu: (e: ReactMouseEvent) => e.preventDefault(),
  })

  /** A day's rows as they show while dragging */
  const layout = (day: DragDay<T>): DragEntry<T>[] => {
    const rows: DragEntry<T>[] = day.items
      .filter((t) => !drag || drag.pointer || rowKey(t) !== drag.key)
      .map((t) => ({ kind: 'row', t, hidden: !!drag && rowKey(t) === drag.key }))
    if (!drag || drag.target.date !== day.date) return rows
    const at = drag.target.before ? rows.findIndex((r) => r.kind === 'row' && !r.hidden && rowKey(r.t) === drag.target.before) : -1
    rows.splice(at < 0 ? rows.length : at, 0, drag.pointer ? { kind: 'slot' } : { kind: 'lifted', t: drag.t })
    return rows
  }

  const ghost = drag?.pointer ? { t: drag.t, top: drag.pointer.y - drag.pointer.offset, left: drag.pointer.left, width: drag.pointer.width } : null
  const target = drag ? drag.target : null

  return { listRef, dragging: drag?.t ?? null, target, ghost, layout, grip, press }
}
