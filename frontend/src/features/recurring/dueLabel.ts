import { daysBetween } from '../../design/dates'

/** How many days until something expected is due, or since it was */
export function dueLabel(date: string, today: string) {
  const days = daysBetween(today, date)
  if (days === 0) return 'Today'
  if (days === 1) return 'Tomorrow'
  if (days > 1) return `In ${days} days`
  return days === -1 ? 'Expected yesterday' : `Expected ${-days} days ago`
}
