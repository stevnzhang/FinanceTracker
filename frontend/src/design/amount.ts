// Typing rules for amount fields: digits only, cut (never rounded) at the cents

const MAX_WHOLE_DIGITS = 9

/** Keeps digits and one decimal point while typing, cutting digits past the cents (6.555 becomes 6.55) */
export function typedAmount(text: string): string {
  const digits = text.replace(/[^0-9.]/g, '')
  const dot = digits.indexOf('.')
  if (dot < 0) return digits.slice(0, MAX_WHOLE_DIGITS)
  const cents = digits.slice(dot + 1).replace(/\./g, '').slice(0, 2)
  return digits.slice(0, Math.min(dot, MAX_WHOLE_DIGITS)) + '.' + cents
}

/** Completes a decimal to cents when leaving the field (6.5 becomes 6.50); whole dollars stay as typed */
export function finishedAmount(text: string): string {
  if (!text.includes('.')) return text
  const [whole, cents] = text.split('.')
  return (whole || '0') + '.' + (cents + '00').slice(0, 2)
}

/** The typed amount for the API, or null when empty or zero */
export function amountValue(text: string): number | null {
  const value = Number(finishedAmount(text))
  return Number.isFinite(value) && value > 0 ? value : null
}

/** An amount typed into a table cell: a leading + or − sets the sign, otherwise it keeps the given one; null when empty or zero */
export function signedAmountValue(text: string, sign: 1 | -1): number | null {
  const trimmed = text.trim()
  const value = amountValue(typedAmount(trimmed))
  if (value === null) return null
  const typed = trimmed.startsWith('+') ? 1 : /^[-−]/.test(trimmed) ? -1 : sign
  return typed * value
}
