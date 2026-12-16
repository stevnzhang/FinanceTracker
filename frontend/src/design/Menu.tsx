import type { MouseEvent, ReactNode } from 'react'
import { CategoryIcon } from './CategoryIcon'
import { Icon } from './Icon'
import type { IconName } from './icons'

/** The box of a desktop dropdown list, as on the Transactions filters */
export const MENU_PANEL = 'z-10 flex flex-col rounded-lg border border-border bg-surface p-1.5 shadow-popover'

/** A field-sized button that opens a dropdown, the same height as an input */
const DROPDOWN_BOX =
  'flex h-13 w-full cursor-pointer items-center gap-2 rounded-lg border bg-surface px-4 text-left text-body text-text ' +
  'md:h-11 md:gap-1.5 md:rounded-md md:px-2.5'

export const DROPDOWN_BUTTON = DROPDOWN_BOX + ' border-border-control'

/** No border until hovered or open, like a quiet Input, for the rows of an edit screen */
export const DROPDOWN_BUTTON_QUIET = DROPDOWN_BOX + ' border-transparent hover:border-border-control aria-expanded:border-border-control'

type MenuOptionProps = {
  id?: string
  label: ReactNode
  /** A second line, such as a balance */
  detail?: ReactNode
  icon?: IconName
  /** Income icons are solid green, as everywhere */
  iconKind?: 'expense' | 'income' | 'transfer'
  selected?: boolean
  /** Highlighted by the arrow keys */
  active?: boolean
  /** Shown faded and can't be picked, such as the account already on the other side of a transfer */
  disabled?: boolean
  onSelect: () => void
}

/** One row of a dropdown list or picker sheet; 64px on phone, 44px on desktop */
export function MenuOption({ id, label, detail, icon, iconKind, selected = false, active = false, disabled = false, onSelect }: MenuOptionProps) {
  return (
    <button
      id={id}
      type="button"
      role="option"
      aria-selected={selected}
      tabIndex={-1}
      disabled={disabled}
      // Keeps focus in the field or list, so it doesn't close before the click lands
      onMouseDown={(e: MouseEvent) => e.preventDefault()}
      onClick={onSelect}
      className={
        'flex min-h-16 w-full shrink-0 items-center gap-3 rounded-lg px-3 text-left text-body md:min-h-11 md:gap-2.5 md:rounded-sm md:px-2.5 md:text-label ' +
        (disabled
          ? 'cursor-default text-text-faint'
          : 'cursor-pointer ' + (selected ? 'bg-accent-tint font-semibold' : active ? 'bg-surface-hover' : 'hover:bg-surface-hover'))
      }
    >
      {icon && <CategoryIcon icon={icon} kind={iconKind} size="menu" />}
      <span className="flex min-w-0 flex-1 flex-col gap-px">
        <span className="truncate">{label}</span>
        {detail && <span className="truncate text-caption font-normal text-text-muted">{detail}</span>}
      </span>
      {selected && <Icon name="check" size={18} className="text-accent" />}
    </button>
  )
}
