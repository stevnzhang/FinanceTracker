import { useCallback, useEffect, useRef, useState, type KeyboardEvent, type ReactNode } from 'react'
import { Button } from '../../design/Button'
import { Dialog } from '../../design/Dialog'
import { Icon } from '../../design/Icon'
import { Input } from '../../design/Input'
import { MenuOption } from '../../design/Menu'
import { Popover } from '../../design/Popover'
import { useIsDesktop } from '../../design/useIsDesktop'
import { TagDot } from './TagChip'
import { nextColor, useTagActions, useTags } from './useTags'

type TriggerProps = { 'aria-haspopup': 'dialog'; 'aria-expanded': boolean; onClick: () => void }

type TagPickerProps = {
  value: string[]
  onChange: (ids: string[]) => void
  /** A button under the list that acts on what is ticked and closes */
  submit?: { label: string; onSubmit: () => void }
  /** The wrapper the desktop list hangs from */
  className?: string
  children: (trigger: TriggerProps) => ReactNode
}

/** Tick any number of tags, or make one from what is typed; a list under the trigger on desktop, a sheet on phones */
export function TagPicker({ value, onChange, submit, className = '', children }: TagPickerProps) {
  const desktop = useIsDesktop()
  const [open, setOpen] = useState(false)
  const close = useCallback(() => setOpen(false), [])
  const trigger = children({ 'aria-haspopup': 'dialog', 'aria-expanded': open, onClick: () => setOpen(!open) })
  const body = (
    <TagList
      value={value}
      onChange={onChange}
      autoFocus={desktop}
      onClose={close}
      submit={
        submit && {
          label: submit.label,
          onSubmit: () => {
            close()
            submit.onSubmit()
          },
        }
      }
    />
  )

  return (
    <span className={'relative flex min-w-0 flex-col ' + className}>
      {trigger}
      {desktop ? (
        open && (
          <Popover role="dialog" label="Tags" align="start" width="w-65" takeFocus={false} onClose={close}>
            {body}
          </Popover>
        )
      ) : (
        <Dialog open={open} onClose={close} title="Tags" fullHeight>
          {body}
        </Dialog>
      )}
    </span>
  )
}

type TagListProps = Pick<TagPickerProps, 'value' | 'onChange' | 'submit'> & { autoFocus: boolean; onClose: () => void }

function TagList({ value, onChange, submit, autoFocus, onClose }: TagListProps) {
  const tags = useTags().data ?? []
  const { create } = useTagActions()
  const [query, setQuery] = useState('')
  const [active, setActive] = useState(0)
  const [problem, setProblem] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  // Made once per name, so trying again can't add it twice
  const id = useRef(crypto.randomUUID())
  const box = useRef<HTMLDivElement>(null)
  useEffect(() => {
    if (autoFocus) box.current?.querySelector('input')?.focus()
  }, [autoFocus])

  const name = query.trim()
  const shown = tags.filter((t) => t.name.toLowerCase().includes(name.toLowerCase()))
  const creatable = name !== '' && !tags.some((t) => t.name.toLowerCase() === name.toLowerCase())
  const rows = shown.length + (creatable ? 1 : 0)
  const at = Math.min(active, rows - 1)

  const toggle = (tag: string) => onChange(value.includes(tag) ? value.filter((v) => v !== tag) : [...value, tag])
  const add = async () => {
    if (busy) return
    setBusy(true)
    setProblem(null)
    try {
      const tag = await create(id.current, name, nextColor(tags))
      id.current = crypto.randomUUID()
      onChange([...value, tag.id])
      setQuery('')
    } catch (error) {
      setProblem((error as Error).message)
    }
    setBusy(false)
  }

  const keys = (e: KeyboardEvent) => {
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') setActive((at + (e.key === 'ArrowDown' ? 1 : -1) + rows) % (rows || 1))
    else if (e.key === 'Enter') {
      if (at >= 0 && at < shown.length) toggle(shown[at].id)
      else if (creatable) void add()
    } else if (e.key === 'Escape') onClose()
    else return
    // Keeps Esc from also closing what the list is in, and Enter from sending its form
    e.preventDefault()
    e.stopPropagation()
  }

  return (
    <div ref={box} className="flex flex-col gap-1.5">
      <Input
        aria-label="Search or create a tag"
        placeholder="Search or create"
        maxLength={20}
        value={query}
        onChange={(e) => {
          setQuery(e.target.value)
          setActive(0)
        }}
        onKeyDown={keys}
      />
      <div role="listbox" aria-label="Tags" aria-multiselectable="true" className="flex flex-col overflow-y-auto md:max-h-60">
        {shown.map((t, i) => (
          <MenuOption
            key={t.id}
            label={
              <span className="flex items-center gap-2.5">
                <TagDot color={t.color} />
                <span className="truncate">{t.name}</span>
              </span>
            }
            selected={value.includes(t.id)}
            active={autoFocus && i === at}
            onSelect={() => toggle(t.id)}
          />
        ))}
        {creatable && (
          <MenuOption
            label={
              <span className="flex items-center gap-2.5">
                <Icon name="plus" size={16} />
                <span className="truncate">Create “{name}”</span>
              </span>
            }
            active={autoFocus && at === shown.length}
            onSelect={() => void add()}
          />
        )}
      </div>
      {problem && (
        <p role="alert" className="px-1 text-caption text-warning">
          {problem}
        </p>
      )}
      {submit && (
        <Button type="button" disabled={value.length === 0} onClick={submit.onSubmit}>
          {submit.label}
        </Button>
      )}
    </div>
  )
}
