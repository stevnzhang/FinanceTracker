import { CategoryIcon } from '../../design/CategoryIcon'
import { Money } from '../../design/Money'
import { isNeutral, useItemLooks, type Item } from './useRecurring'

type ItemRowProps = { item: Item; detail: string; onOpen: (key: string) => void }

/** One recurring item in a list; detail is its second line */
export function ItemRow({ item, detail, onOpen }: ItemRowProps) {
  const looks = useItemLooks()
  return (
    <button
      type="button"
      onClick={() => onOpen(item.key)}
      className="flex min-h-14 w-full cursor-pointer items-center gap-3 px-4 py-2 text-left text-body text-text hover:bg-surface-hover"
    >
      <CategoryIcon {...looks.icon(item)} size="row" />
      <span className="flex min-w-0 flex-1 flex-col">
        <span className="truncate font-medium">{item.name}</span>
        <span className="truncate text-caption text-text-muted">{detail}</span>
      </span>
      <Money amount={item.amount} signed={item.type === 'Income'} transfer={isNeutral(item.type)} className="font-semibold" />
      <span aria-hidden="true" className="text-title text-chevron">
        ›
      </span>
    </button>
  )
}
