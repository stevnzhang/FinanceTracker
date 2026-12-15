// The only way amounts are displayed; formatting only, totals come from the server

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
  className?: string
}

const MINUS = '−' // a real minus sign, the width of a digit

function formatMoney(amount: number, { currency = 'USD', abbreviate = false } = {}): string {
  const abs = Math.abs(amount)
  if (abbreviate && abs >= 1000) {
    const [value, suffix] = abs >= 1_000_000 ? [abs / 1_000_000, 'M'] : [abs / 1000, 'k']
    const short = new Intl.NumberFormat('en-US', {
      style: 'currency',
      currency,
      maximumFractionDigits: 1,
    }).format(value)
    return short + suffix
  }
  return new Intl.NumberFormat('en-US', {
    style: 'currency',
    currency,
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(abs)
}

export function Money({ amount, currency, signed = false, transfer = false, abbreviate = false, className }: MoneyProps) {
  const text = formatMoney(amount, { currency, abbreviate })
  const isIn = amount > 0
  const sign = amount < 0 ? MINUS : signed && isIn ? '+' : ''
  const color = transfer ? 'text-transfer-ink' : signed && isIn ? 'text-accent' : ''

  return (
    <span className={['tabular-nums whitespace-nowrap', color, className].filter(Boolean).join(' ')}>
      {sign}
      {text}
    </span>
  )
}
