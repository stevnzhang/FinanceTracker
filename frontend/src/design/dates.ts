// Display labels for transaction dates, which are plain calendar days (yyyy-mm-dd) with no time or zone

/** Today's calendar day in the given IANA time zone, as yyyy-mm-dd */
export function todayIn(timeZone: string, now = new Date()): string {
  // The en-CA locale writes dates as yyyy-mm-dd
  return new Intl.DateTimeFormat('en-CA', { timeZone, year: 'numeric', month: '2-digit', day: '2-digit' }).format(now)
}

/** The day a number of days from the given one, as yyyy-mm-dd */
export function addDays(day: string, days: number): string {
  const date = asUtc(day)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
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

/** Short date in lists: "Jan 25", with the year when it isn't this year */
export function shortDay(day: string, today: string): string {
  return format(day, { month: 'short', day: 'numeric', ...yearIfOther(day, today) })
}

function asUtc(day: string): Date {
  return new Date(`${day}T00:00:00Z`)
}

function yearIfOther(day: string, today: string): Intl.DateTimeFormatOptions {
  return day.slice(0, 4) === today.slice(0, 4) ? {} : { year: 'numeric' }
}

function format(day: string, options: Intl.DateTimeFormatOptions): string {
  return new Intl.DateTimeFormat('en-US', { ...options, timeZone: 'UTC' }).format(asUtc(day))
}
