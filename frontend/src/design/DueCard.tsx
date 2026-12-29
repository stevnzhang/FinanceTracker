import { Icon } from './Icon'
import type { IconName } from './icons'
import { Money } from './Money'

type DueCardProps = {
  /** Read out and shown on hover, such as "Netflix" */
  name: string
  icon: IconName
  /** Negative for money out */
  amount: number
  kind: 'expense' | 'income' | 'transfer'
  onClick: () => void
}

const COLORS = { expense: 'bg-surface-subtle', income: 'bg-accent-tint text-accent-strong', transfer: 'bg-transfer text-transfer-ink' }

/** Something expected on a day of the DayStrip: its icon over the exact amount */
export function DueCard({ name, icon, amount, kind, onClick }: DueCardProps) {
  return (
    <button
      type="button"
      title={name}
      onClick={onClick}
      className={'flex min-h-11 w-full cursor-pointer flex-col items-center justify-center gap-0.5 rounded-md px-1 py-1.5 text-micro font-semibold hover:opacity-80 ' + COLORS[kind]}
    >
      <Icon name={icon} size={16} />
      <span className="sr-only">{name}</span>
      <Money amount={amount} signed={kind === 'income'} transfer={kind === 'transfer'} />
    </button>
  )
}
