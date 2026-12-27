// The split editor's sums, all in whole cents
import { finishedAmount } from '../../design/amount'
import { formatMoney } from '../../design/moneyText'
import type { Transaction } from './useTransactions'

export type SplitLine = {
  key: string
  categoryId: string | null
  /** As typed, without a sign; null takes what is left */
  amount: string | null
  /** Goes against the transaction, such as cashback inside a purchase */
  opposite: boolean
}

export const toCents = (text: string) => Math.round(Number(finishedAmount(text)) * 100) || 0

const amountText = (cents: number) => (cents > 0 ? (cents / 100).toFixed(2) : '')

const newLine = (): SplitLine => ({ key: crypto.randomUUID(), categoryId: null, amount: null, opposite: false })

export const linesOf = (t: Transaction): SplitLine[] =>
  t.lines.map((l) => ({
    key: l.id,
    categoryId: l.categoryId,
    amount: Math.abs(l.amount).toFixed(2),
    opposite: l.amount * t.amount < 0,
  }))

/** Two lines: the category it had with the full amount, and one that takes what is left */
export const startSplit = (categoryId: string | null, amount: string): SplitLine[] => [
  { ...newLine(), categoryId, amount },
  newLine(),
]

/** Each line's cents in the transaction's direction, and what is still left to assign */
export function resolve(lines: SplitLine[], total: number) {
  const typed = lines.map((l) => (l.amount === null ? 0 : (l.opposite ? -1 : 1) * toCents(l.amount)))
  const rest = total - typed.reduce((a, b) => a + b, 0)
  const cents = lines.map((l, i) => (l.amount === null ? Math.max(0, rest) : typed[i]))
  return { cents, left: total - cents.reduce((a, b) => a + b, 0) }
}

/** The new last line takes what is left; the one that did before keeps its amount */
export function addLine(lines: SplitLine[], total: number): SplitLine[] {
  const { cents } = resolve(lines, total)
  return [...lines.map((l, i) => (l.amount === null ? { ...l, amount: amountText(cents[i]) } : l)), newLine()]
}

/** Why the lines can't be saved yet; an empty message needs none, since the missing category shows on its line */
export function splitProblem(lines: SplitLine[], total: number): string | null {
  const { cents, left } = resolve(lines, total)
  if (left > 0) return `${formatMoney(left / 100)} left to assign`
  if (left < 0) return `${formatMoney(left / 100)} too much`
  const missing = lines.some((l) => !l.categoryId)
  if (missing) return ''
  return cents.includes(0) ? 'Enter every amount' : null
}

/** The lines as the update takes them; one line is an ordinary transaction with the full amount */
export function requestLines(lines: SplitLine[], total: number, direction: 1 | -1) {
  const cents = lines.length === 1 ? [total] : resolve(lines, total).cents
  return lines.map((l, i) => ({ categoryId: l.categoryId, amount: (direction * cents[i]) / 100 }))
}

export const sameLines = (t: Transaction, lines: { categoryId: string | null; amount: number }[]) =>
  t.lines.length === lines.length && lines.every((l, i) => l.categoryId === t.lines[i].categoryId && l.amount === t.lines[i].amount)
