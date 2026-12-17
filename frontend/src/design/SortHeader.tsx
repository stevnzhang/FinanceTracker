import { Icon } from './Icon'

type SortHeaderProps = {
  label: string
  /** desc is High to Low, asc Low to High, null not sorted by this column */
  direction: 'desc' | 'asc' | null
  /** Says what the next click does or what it is now, such as "Amount: High to Low" */
  title: string
  onClick: () => void
}

/** A column header that sorts its table; each click moves to the next order, green while it sorts */
export function SortHeader({ label, direction, title, onClick }: SortHeaderProps) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-label={title}
      data-tooltip={title}
      className={
        'flex h-7 cursor-pointer items-center gap-1 rounded-sm pr-2.5 pl-1.5 text-caption font-semibold ' +
        (direction ? 'bg-accent-tint text-accent-strong' : 'text-text-muted hover:bg-surface-hover')
      }
    >
      <Icon name={direction === 'desc' ? 'sortDown' : direction === 'asc' ? 'sortUp' : 'sort'} size={16} />
      {label}
    </button>
  )
}
