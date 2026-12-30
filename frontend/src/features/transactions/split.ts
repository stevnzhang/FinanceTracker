// The split editor's sums, all in whole cents
import { finishedAmount } from '../../design/amount'
import { formatMoney } from '../../design/moneyText'
import { sameTags } from '../tags/useTags'
import type { Transaction } from './useTransactions'

export type SplitLine = {
  key: string
  categoryId: string | null
  /** As typed, without a sign; null takes what is left */
  amount: string | null
  /** Goes against the transaction, such as cashback inside a purchase */
  opposite: boolean
  tagIds: string[]
}

export const toCents = (text: string) => Math.round(Number(finishedAmount(text)) * 100) || 0

const amountText = (cents: number) => (cents > 0 ? (cents / 100).toFixed(2) : '')

const newLine = (tagIds: string[]): SplitLine => ({ key: crypto.randomUUID(), categoryId: null, amount: null, opposite: false, tagIds })

/** One line always takes what is left, so the others can change and still add up: the last one, other than the one just typed in */
function balance(lines: SplitLine[], typed?: string): SplitLine[] {
  if (lines.length < 2 || lines.some((l) => l.amount === null)) return lines
  const rest = lines.findLast((l) => l.key !== typed && !l.opposite)
  return lines.map((l) => (l === rest ? { ...l, amount: null } : l))
}

export const setAmount = (lines: SplitLine[], key: string, amount: string) =>
  balance(
    lines.map((l) => (l.key === key ? { ...l, amount } : l)),
    key,
  )

export const removeLine = (lines: SplitLine[], key: string) => balance(lines.filter((l) => l.key !== key))

export const linesOf = (t: Transaction): SplitLine[] =>
  balance(
    t.lines.map((l) => ({
      key: l.id,
      categoryId: l.categoryId,
      amount: Math.abs(l.amount).toFixed(2),
      opposite: l.amount * t.amount < 0,
      tagIds: l.tagIds,
    })),
  )

/** Two lines: the category it had with the full amount, and one that takes what is left; both start with the charge's tags */
export const startSplit = (categoryId: string | null, amount: string, tagIds: string[]): SplitLine[] => [
  { ...newLine(tagIds), categoryId, amount },
  newLine(tagIds),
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
  return [...lines.map((l, i) => (l.amount === null ? { ...l, amount: amountText(cents[i]) } : l)), newLine(lines[0].tagIds)]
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
  return lines.map((l, i) => ({ categoryId: l.categoryId, amount: (direction * cents[i]) / 100, tagIds: l.tagIds }))
}

export const sameLines = (t: Transaction, lines: { categoryId: string | null; amount: number; tagIds: string[] }[]) =>
  t.lines.length === lines.length &&
  lines.every((l, i) => l.categoryId === t.lines[i].categoryId && l.amount === t.lines[i].amount && sameTags(l.tagIds, t.lines[i].tagIds))
