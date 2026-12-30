import { Icon } from '../../design/Icon'
import { TAG_CHIP } from '../../design/patterns'
import { tagColor, useTagged } from './useTags'

export const TagDot = ({ color }: { color: number }) => (
  <span aria-hidden="true" className="size-2.5 shrink-0 rounded-full" style={{ background: tagColor(color) }} />
)

/** With onRemove it ends in an ×, whose tap area on phones reaches past the pill */
export const TagChip = ({ name, color, onRemove }: { name: string; color: number; onRemove?: () => void }) => (
  <span className={TAG_CHIP + (onRemove ? ' py-0 pr-0' : ' py-0.5 pr-2')}>
    <TagDot color={color} />
    <span className="truncate">{name}</span>
    {onRemove && (
      <button
        type="button"
        aria-label={`Remove ${name}`}
        onClick={onRemove}
        className="-my-2 -ml-1.5 flex h-11 w-10 shrink-0 cursor-pointer items-center justify-center rounded-full text-text-muted hover:text-text md:my-0 md:size-7"
      >
        <Icon name="x" size={16} />
      </button>
    )}
  </span>
)

/** A desktop row's tags as dots, named in the tooltip */
export function TagDots({ ids }: { ids: string[] }) {
  const tags = useTagged(ids)
  if (tags.length === 0) return null
  const names = tags.map((t) => t.name).join(', ')
  return (
    <span role="img" aria-label={`Tags: ${names}`} data-tooltip={names} tabIndex={0} className="flex shrink-0 items-center gap-1 rounded-sm p-1">
      {tags.map((t) => (
        <TagDot key={t.id} color={t.color} />
      ))}
    </span>
  )
}
