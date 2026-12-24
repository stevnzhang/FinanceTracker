import { useEffect, useLayoutEffect, useRef, useState } from 'react'

// How long a pointer rests on something before its tooltip shows, half the browser's own wait
const WAIT_MS = 250

// Space kept between the element and its tooltip, and between the tooltip and the window's edge
const GAP = 6

type Shown = { anchor: Element; text: string }

// With data-tooltip-if-cut, only text that doesn't fit its element has a tooltip
const textOf = (anchor: Element | null) =>
  anchor?.hasAttribute('data-tooltip-if-cut') && anchor.scrollWidth <= anchor.clientWidth ? null : anchor?.getAttribute('data-tooltip')

const find = (target: EventTarget | null) => (target instanceof Element ? target.closest('[data-tooltip]') : null)

/** Shows the data-tooltip of whatever is hovered or focused from the keyboard; mounted once for the whole app */
export function Tooltips() {
  const [shown, setShown] = useState<Shown | null>(null)
  const panel = useRef<HTMLDivElement>(null)

  useEffect(() => {
    let current: Element | null = null
    let visible = false
    let timer: ReturnType<typeof setTimeout> | undefined
    const show = (anchor: Element | null) => {
      if (anchor === current) return
      clearTimeout(timer)
      current = anchor
      const text = textOf(anchor)
      if (!anchor || !text) return hide()
      const now = () => {
        visible = true
        setShown({ anchor, text })
      }
      // Moving straight from one tooltip to the next skips the wait, as the browser does
      if (visible) now()
      else {
        setShown(null)
        timer = setTimeout(now, WAIT_MS)
      }
    }
    const hide = () => {
      clearTimeout(timer)
      current = null
      visible = false
      setShown(null)
    }
    const over = (e: PointerEvent) => {
      if (e.pointerType !== 'touch' && !e.buttons) show(find(e.target))
    }
    const focus = (e: FocusEvent) => {
      const anchor = find(e.target)
      if (anchor && (e.target as Element).matches(':focus-visible')) show(anchor)
    }
    const listeners = [
      ['pointerover', over],
      ['focusin', focus],
      ['focusout', hide],
      ['pointerdown', hide],
      ['keydown', hide],
      ['scroll', hide],
    ] as const
    for (const [type, fn] of listeners) document.addEventListener(type, fn as EventListener, true)
    document.documentElement.addEventListener('pointerleave', hide)
    return () => {
      for (const [type, fn] of listeners) document.removeEventListener(type, fn as EventListener, true)
      document.documentElement.removeEventListener('pointerleave', hide)
      clearTimeout(timer)
    }
  }, [])

  useLayoutEffect(() => {
    const p = panel.current
    if (!shown || !p) return
    // The top layer keeps tables and dialogs from cutting it off
    p.showPopover()
    const a = shown.anchor.getBoundingClientRect()
    const below = a.bottom + GAP
    const top = below + p.offsetHeight > window.innerHeight - GAP ? a.top - GAP - p.offsetHeight : below
    const left = Math.min(a.left + a.width / 2 - p.offsetWidth / 2, document.documentElement.clientWidth - GAP - p.offsetWidth)
    p.style.top = `${Math.max(GAP, top)}px`
    p.style.left = `${Math.max(GAP, left)}px`
  }, [shown])

  if (!shown) return null
  return (
    <div
      ref={panel}
      popover="manual"
      role="tooltip"
      className="pointer-events-none fixed inset-auto m-0 w-max max-w-65 rounded-md border border-border bg-surface px-3 py-2 text-left text-label break-words whitespace-pre-wrap text-text shadow-popover"
    >
      {shown.text}
    </div>
  )
}
