import { Icon } from './Icon'
import type { IconName } from './icons'
import type { SliceColor } from './slices'

type CategoryIconProps = {
  icon: IconName
  /** Income uses solid green; transfers grey; unknown (no category yet) a warning tint */
  kind?: 'expense' | 'income' | 'transfer' | 'unknown'
  /** Selected in a picker: solid green */
  selected?: boolean
  /** list 40px · grid 44px · picker 46px · menu 28px and row 32px on desktop, 40px on phone */
  /** A donut slice's color in place of the kind's, so the row and its slice match */
  color?: SliceColor
  size?: 'list' | 'grid' | 'picker' | 'menu' | 'row'
}

const SIZES = { list: 'size-icon-list', grid: 'size-icon-grid', picker: 'size-icon-picker', menu: 'size-icon-list md:size-7', row: 'size-icon-list md:size-8' } as const

export function CategoryIcon({ icon, kind = 'expense', selected = false, color, size = 'list' }: CategoryIconProps) {
  const colors = color
    ? ''
    : selected || kind === 'income'
      ? 'bg-accent text-on-accent'
      : kind === 'transfer'
        ? 'bg-transfer text-transfer-ink'
        : kind === 'unknown'
          ? 'bg-warning-tint text-warning'
          : 'bg-icon-circle text-accent'

  return (
    <span className={`inline-flex shrink-0 items-center justify-center rounded-full ${SIZES[size]} ${colors}`} style={color && { backgroundColor: color.fill, color: color.ink }}>
      <Icon name={kind === 'transfer' && !icon.startsWith('transfer') ? 'transfer' : icon} size={size === 'list' ? 18 : size === 'row' ? 16 : 20} />
    </span>
  )
}
