import { useId, useState, type FormEvent } from 'react'
import { Button } from '../../design/Button'
import { Dialog } from '../../design/Dialog'
import { Icon } from '../../design/Icon'
import { Field, Input } from '../../design/Input'
import { LoadError } from '../../design/LoadError'
import { SkeletonRow } from '../../design/Skeleton'
import { useToast } from '../../design/useToast'
import { TagDot } from '../tags/TagChip'
import { ColorSwatches } from '../tags/ColorSwatches'
import { nextColor, useTagActions, useTags, type Tag } from '../tags/useTags'
import { useAttempt } from './useCategorySettings'

/** Your tags by name; a row opens it to rename, recolor or delete */
export function TagsSection() {
  const tags = useTags()
  const toast = useToast()
  const actions = useTagActions()
  const [opened, setOpened] = useState<Tag | 'new' | null>(null)
  const [problem, setProblem] = useState<string | null>(null)

  if (tags.isError) return <LoadError className="py-3" busy={tags.isFetching} onRetry={() => void tags.refetch()} />
  if (!tags.data) return <SkeletonRow />

  const remove = async (tag: Tag) => {
    setOpened(null)
    setProblem(null)
    try {
      await actions.remove(tag.id)
      toast(`Deleted ${tag.name}`, () => actions.restore(tag.id))
    } catch (error) {
      setProblem((error as Error).message)
    }
  }

  return (
    <div className="flex flex-col">
      {problem && (
        <p role="alert" className="px-3.5 py-2 text-label text-warning md:px-0">
          {problem}
        </p>
      )}
      {tags.data.map((t) => (
        <button
          key={t.id}
          type="button"
          onClick={() => setOpened(t)}
          className="flex min-h-15 cursor-pointer items-center gap-3 border-b border-divider px-3.5 py-2 text-left md:px-0"
        >
          <TagDot color={t.color} />
          <span className="min-w-0 flex-1 truncate text-body font-medium">{t.name}</span>
          <span className="text-label text-text-muted">
            {t.count} {t.count === 1 ? 'transaction' : 'transactions'}
          </span>
          <span aria-hidden="true" className="text-title text-chevron">
            ›
          </span>
        </button>
      ))}
      <Button variant="quiet" className="self-start max-md:mx-1 md:-ml-2.5 md:mt-1.5" onClick={() => setOpened('new')}>
        <Icon name="plus" size={16} />
        Add tag
      </Button>
      {opened && (
        <TagDialog
          tag={opened === 'new' ? null : opened}
          color={opened === 'new' ? nextColor(tags.data) : opened.color}
          onClose={() => setOpened(null)}
          onDelete={opened === 'new' ? undefined : () => void remove(opened)}
        />
      )}
    </div>
  )
}

type TagDialogProps = { tag: Tag | null; color: number; onClose: () => void; onDelete?: () => void }

function TagDialog({ tag, color: first, onClose, onDelete }: TagDialogProps) {
  const formId = useId()
  const toast = useToast()
  const actions = useTagActions()
  const { attempt, problem, busy } = useAttempt()
  const [id] = useState(() => crypto.randomUUID())
  const [name, setName] = useState(tag?.name ?? '')
  const [color, setColor] = useState(first)
  const trimmed = name.trim()
  const ready = trimmed !== '' && (!tag || trimmed !== tag.name || color !== tag.color)

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    if (!ready || busy) return
    const saved = await attempt(async () => {
      if (!tag) await actions.create(id, trimmed, color)
      else await actions.update(tag.id, trimmed, color)
    })
    if (!saved) return
    onClose()
    if (tag) toast(`Saved ${trimmed}`, () => actions.update(tag.id, tag.name, tag.color))
  }

  return (
    <Dialog
      open
      onClose={onClose}
      title={tag ? 'Edit tag' : 'New tag'}
      footer={
        <Button type="submit" form={formId} disabled={!ready || busy}>
          Save
        </Button>
      }
    >
      <form id={formId} onSubmit={submit} className="flex flex-col gap-4">
        <Field label="Name">
          <Input data-autofocus={tag ? undefined : true} value={name} onChange={(e) => setName(e.target.value)} maxLength={20} />
        </Field>
        <ColorSwatches value={color} onChange={setColor} />
        {problem && (
          <p role="alert" className="text-label text-warning">
            {problem}
          </p>
        )}
        {onDelete && (
          <button type="button" onClick={onDelete} className="min-h-11 cursor-pointer self-start text-body font-semibold text-danger">
            Delete tag
          </button>
        )}
      </form>
    </Dialog>
  )
}
