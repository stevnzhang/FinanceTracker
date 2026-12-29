// The only way amounts are displayed; formatting only, totals come from the server
import { formatMoney, MINUS } from './moneyText'

type MoneyProps = {
  /** Amount from the API in the account's currency; negative = money out */
  amount: number
  currency?: string
  /** Show "+" on inflows in the income color, as in transaction lists */
  signed?: boolean
  /** Transfers are neutral: never shown as income */
  transfer?: boolean
  /** Dashboard tiles only ($12.4k); lists and details never abbreviate */
  abbreviate?: boolean
  /** Greyed, as an ignored transaction's amount */
  muted?: boolean
  className?: string
}

export function Money({ amount, currency, signed = false, transfer = false, abbreviate = false, muted = false, className }: MoneyProps) {
  const text = formatMoney(amount, { currency, abbreviate })
  const isIn = amount > 0
  const sign = amount < 0 ? MINUS : signed && isIn ? '+' : ''
  const color = muted ? 'text-text-muted' : transfer ? 'text-transfer-ink' : signed && isIn ? 'text-accent' : ''

  return (
    <span className={['tabular-nums whitespace-nowrap', color, className].filter(Boolean).join(' ')}>
      {sign}
      {text}
    </span>
  )
}
