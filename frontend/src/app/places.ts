import type { IconName } from '../design/icons'

export type Place = { path: string; label: string; icon: IconName }

const HOME: Place = { path: '/', label: 'Home', icon: 'home' }
const TRANSACTIONS: Place = { path: '/transactions', label: 'Transactions', icon: 'transactions' }
const SPENDING: Place = { path: '/spending', label: 'Spending', icon: 'spending' }
const BUDGET: Place = { path: '/budget', label: 'Budget', icon: 'coins' }
const RECURRING: Place = { path: '/recurring', label: 'Recurring', icon: 'calendar' }
const INBOX: Place = { path: '/inbox', label: 'Inbox', icon: 'inbox' }
const ACCOUNTS: Place = { path: '/accounts', label: 'Accounts', icon: 'accounts' }
export const SETTINGS: Place = { path: '/settings', label: 'Settings', icon: 'settings' }
export const MORE: Place = { path: '/more', label: 'More', icon: 'more' }

/** The desktop sidebar from the top; Settings sits apart at the bottom */
export const SIDEBAR: Place[] = [HOME, TRANSACTIONS, SPENDING, BUDGET, RECURRING, INBOX, ACCOUNTS]

/** The phone tabs, with + between the second and third */
export const TABS: Place[] = [HOME, TRANSACTIONS, SPENDING, MORE]

/** What the phone's More tab lists */
export const MORE_ROWS: Place[] = [BUDGET, RECURRING, INBOX, ACCOUNTS, SETTINGS]

export const INBOX_PATH = INBOX.path

/** The waiting count as a badge shows it */
export const countText = (count: number) => (count > 99 ? '99+' : String(count))
