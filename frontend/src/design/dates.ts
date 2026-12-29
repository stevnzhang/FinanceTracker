// Display labels for transaction dates, which are plain calendar days (yyyy-mm-dd) with no time or zone

/** Today's calendar day in the given IANA time zone, as yyyy-mm-dd */
export function todayIn(timeZone: string, now = new Date()): string {
  // The en-CA locale writes dates as yyyy-mm-dd
  return formatter('en-CA', { timeZone, year: 'numeric', month: '2-digit', day: '2-digit' }).format(now)
}

/** The day a number of days from the given one, as yyyy-mm-dd */
export function addDays(day: string, days: number): string {
  const date = asUtc(day)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}

/** How many days the second day is after the first, negative when it is before */
export function daysBetween(from: string, to: string): number {
  return (asUtc(to).getTime() - asUtc(from).getTime()) / 86_400_000
}

/** The Sunday a day's week starts on */
export function weekStart(day: string): string {
  return addDays(day, -asUtc(day).getUTCDay())
}

/** Day header: "Monday, Jan 25", or "Mon, Jan 25" when short; the year is added when it isn't this year */
export function dayHeader(day: string, today: string, { short = false } = {}): string {
  return format(day, { weekday: short ? 'short' : 'long', month: 'short', day: 'numeric', ...yearIfOther(day, today) })
}

/** Date in entry forms: "Today, Jan 28", "Yesterday, Jan 27" or "Mon, Jan 25"; short drops the date from the first two */
export function entryDate(day: string, today: string, { short = false } = {}): string {
  const near = day === today ? 'Today' : day === addDays(today, -1) ? 'Yesterday' : null
  if (near && short) return near
  const date = format(day, { month: 'short', day: 'numeric', ...yearIfOther(day, today) })
  return `${near ?? format(day, { weekday: 'short' })}, ${date}`
}

/** The same day a number of months away, or the month's last day if it is shorter */
export function addMonths(day: string, months: number): string {
  const date = asUtc(day.slice(0, 7) + '-01')
  date.setUTCMonth(date.getUTCMonth() + months)
  const month = date.toISOString().slice(0, 7)
  return `${month}-${String(Math.min(Number(day.slice(8)), daysInMonth(month))).padStart(2, '0')}`
}

/** How many days a month (yyyy-mm) has */
export function daysInMonth(month: string): number {
  return new Date(Date.UTC(Number(month.slice(0, 4)), Number(month.slice(5, 7)), 0)).getUTCDate()
}

/** Calendar heading: "December 2026" */
export function monthLabel(day: string): string {
  return format(day, { month: 'long', year: 'numeric' })
}

/** A month with its year said elsewhere: "Jan" */
export function monthName(day: string): string {
  return format(day, { month: 'short' })
}

/** Month pill on phone: "Jan 2027" */
export function monthShort(day: string): string {
  return format(day, { month: 'short', year: 'numeric' })
}

/** Short date in lists: "Jan 25", with the year when it isn't this year */
export function shortDay(day: string, today: string): string {
  return format(day, { month: 'short', day: 'numeric', ...yearIfOther(day, today) })
}

/** Two days as a range: "Jan 5 – Jan 20" */
export function rangeLabel(from: string, to: string, today: string): string {
  return `${shortDay(from, today)} – ${shortDay(to, today)}`
}

/** When a change was saved, in the given time zone: "Today, 3:42 PM", "Yesterday, 8:15 PM" or "Jan 27, 9:03 AM" */
export function changedAt(instant: string, timeZone: string, today: string): string {
  const moment = new Date(instant)
  const day = todayIn(timeZone, moment)
  const time = formatter('en-US', { timeZone, hour: 'numeric', minute: '2-digit' }).format(moment)
  const near = day === today ? 'Today' : day === addDays(today, -1) ? 'Yesterday' : null
  return `${near ?? shortDay(day, today)}, ${time}`
}

function asUtc(day: string): Date {
  return new Date(`${day}T00:00:00Z`)
}

function yearIfOther(day: string, today: string): Intl.DateTimeFormatOptions {
  return day.slice(0, 4) === today.slice(0, 4) ? {} : { year: 'numeric' }
}

function format(day: string, options: Intl.DateTimeFormatOptions): string {
  return formatter('en-US', { ...options, timeZone: 'UTC' }).format(asUtc(day))
}

// Formatters are slow to create, especially in Safari, so each one is made once and kept
const formatters = new Map<string, Intl.DateTimeFormat>()

function formatter(locale: string, options: Intl.DateTimeFormatOptions): Intl.DateTimeFormat {
  const key = locale + JSON.stringify(options)
  let made = formatters.get(key)
  if (!made) {
    made = new Intl.DateTimeFormat(locale, options)
    formatters.set(key, made)
  }
  return made
}
