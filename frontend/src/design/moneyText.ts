// Money as text, for places that can't hold the Money component such as toasts

const MINUS = '−' // a real minus sign, the width of a digit

export function formatMoney(amount: number, { currency = 'USD', abbreviate = false } = {}): string {
  const abs = Math.abs(amount)
  if (abbreviate && abs >= 1000) {
    const [value, suffix] = abs >= 1_000_000 ? [abs / 1_000_000, 'M'] : [abs / 1000, 'k']
    return formatter(currency, 1, 0).format(value) + suffix
  }
  return formatter(currency, 2, 2).format(abs)
}

// Formatters are slow to create, especially in Safari, so each one is made once and kept
const formatters = new Map<string, Intl.NumberFormat>()

function formatter(currency: string, maximumFractionDigits: number, minimumFractionDigits: number): Intl.NumberFormat {
  const key = `${currency}:${maximumFractionDigits}:${minimumFractionDigits}`
  let made = formatters.get(key)
  if (!made) {
    made = new Intl.NumberFormat('en-US', { style: 'currency', currency, minimumFractionDigits, maximumFractionDigits })
    formatters.set(key, made)
  }
  return made
}

/** "−$6.50", or "+$6.50" for money in when signed */
export function moneyText(amount: number, { signed = false } = {}): string {
  const sign = amount < 0 ? MINUS : signed && amount > 0 ? '+' : ''
  return sign + formatMoney(amount)
}

export { MINUS }
