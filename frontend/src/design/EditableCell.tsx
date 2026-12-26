import { useRef, useState, type ButtonHTMLAttributes, type HTMLAttributes, type InputHTMLAttributes } from 'react'

// Text sits 10px in from the cell's edge in every state, so a column lines up with its header
const BOX = 'flex h-8.5 w-full min-w-0 items-center rounded-md border px-2.25'

/** The look of a cell's text box: a 2px green border, text still 10px in */
export const CELL_INPUT = 'h-8.5 w-full min-w-0 rounded-md border-2 border-accent bg-surface px-2 text-text outline-none'

type CellButtonProps = ButtonHTMLAttributes<HTMLButtonElement> & {
  /** Its panel is open */
  open?: boolean
  align?: 'start' | 'end'
}

/** A desktop table cell that changes in place: plain text until hovered, then a box; a click opens its editor */
export function CellButton({ open = false, align = 'start', className, children, ...props }: CellButtonProps) {
  return (
    <button
      type="button"
      className={
        `${BOX} cursor-pointer text-left ${align === 'end' ? 'justify-end' : ''} ` +
        (open ? 'border-accent bg-surface' : 'border-transparent hover:border-border-control hover:bg-surface') +
        ` ${className ?? ''}`
      }
      {...props}
    >
      <span className="truncate">{children}</span>
    </button>
  )
}

/** A cell that can't be changed, lined up with the ones that can */
export function CellText({ align = 'start', className, children, ...props }: HTMLAttributes<HTMLSpanElement> & { align?: 'start' | 'end' }) {
  return (
    <span className={`${BOX} border-transparent ${align === 'end' ? 'justify-end' : ''} ${className ?? ''}`} {...props}>
      <span className="truncate">{children}</span>
    </span>
  )
}

type CellInputProps = Omit<InputHTMLAttributes<HTMLInputElement>, 'value' | 'defaultValue' | 'onChange' | 'onBlur' | 'onKeyDown'> & {
  /** The text it starts with, all selected */
  initial: string
  onCommit: (text: string) => void
  onCancel: () => void
  align?: 'start' | 'end'
}

/** A cell's text box: Enter or leaving it saves, Esc puts the cell back as it was */
export function CellInput({ initial, onCommit, onCancel, align = 'start', className, ...props }: CellInputProps) {
  const [text, setText] = useState(initial)
  const done = useRef(false)
  const finish = (save: boolean) => {
    if (done.current) return
    done.current = true
    if (save) onCommit(text)
    else onCancel()
  }

  return (
    <input
      // The cell opens on a click, so the box takes the focus at once
      autoFocus
      autoComplete="off"
      value={text}
      onChange={(e) => setText(e.target.value)}
      onFocus={(e) => e.currentTarget.select()}
      onBlur={() => finish(true)}
      onKeyDown={(e) => {
        if (e.key !== 'Enter' && e.key !== 'Escape') return
        e.preventDefault()
        e.stopPropagation()
        finish(e.key === 'Enter')
      }}
      className={`${CELL_INPUT} ${align === 'end' ? 'text-right' : ''} ${className ?? ''}`}
      {...props}
    />
  )
}
