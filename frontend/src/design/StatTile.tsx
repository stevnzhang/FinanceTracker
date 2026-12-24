import type { ReactNode } from 'react'
import { Money } from './Money'

type StatTileProps = {
  label: string
  /** A quiet word after the label, such as "Fixed" */
  tag?: string
  amount: number
  /** Shows a plus or minus sign, as for money back */
  signed?: boolean
  /** Beside the amount: how it compares, such as "$12.00 under" */
  comparison?: ReactNode
  /** Under the amount, such as a UsualBar */
  bar?: ReactNode
  /** The last line, such as "Usually $132.00" */
  note?: ReactNode
  onClick: () => void
}

/** Desktop: one figure of several with how it compares; a click opens what is behind it */
export function StatTile({ label, tag, amount, signed, comparison, bar, note, onClick }: StatTileProps) {
  return (
    <button
      type="button"
      onClick={onClick}
      className="flex cursor-pointer flex-col gap-1.5 rounded-lg border border-border bg-surface px-4.5 py-4 text-left hover:bg-surface-hover"
    >
      <span className="w-full truncate text-body font-medium">
        {label}
        {tag && <span className="ml-1.5 text-micro font-normal text-text-muted">{tag}</span>}
      </span>
      <span className="flex w-full items-baseline justify-between gap-2">
        <Money amount={amount} signed={signed} className="text-title font-semibold" />
        {comparison}
      </span>
      <span className="flex h-3 w-full items-center">{bar}</span>
      <span className="h-4 text-caption text-text-muted">{note}</span>
    </button>
  )
}
