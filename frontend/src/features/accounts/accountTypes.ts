import type { components } from '../../api/schema'
import type { IconName } from '../../design/icons'

export type Account = components['schemas']['AccountResponse']
type AccountType = components['schemas']['AccountType']
type AccountClass = components['schemas']['AccountClass']
type TrackedBy = components['schemas']['TrackedBy']

const TYPES: Record<AccountType, { label: string; icon: IconName }> = {
  Checking: { label: 'Checking', icon: 'bank' },
  CreditCard: { label: 'Credit card', icon: 'card' },
  Savings: { label: 'Savings', icon: 'savings' },
  Cash: { label: 'Cash', icon: 'cash' },
  PaymentApp: { label: 'Payment app', icon: 'phone' },
  Brokerage: { label: 'Brokerage', icon: 'brokerage' },
  Retirement: { label: 'Retirement', icon: 'growth' },
  Loan: { label: 'Loan', icon: 'receipt' },
  Other: { label: 'Other', icon: 'misc' },
}

export const typeLabel = (type: AccountType) => TYPES[type].label
export const typeIcon = (type: AccountType) => TYPES[type].icon

/** The choices in the add form; class null means the form asks whether it is money you have or owe */
export type TypeChoice = {
  type: AccountType
  class: AccountClass | null
  trackedBy: TrackedBy
  countsAsSaving: boolean
  placeholder: string
}

export const TYPE_CHOICES: TypeChoice[] = [
  { type: 'Checking', class: 'Asset', trackedBy: 'Transactions', countsAsSaving: false, placeholder: 'e.g. Chase Checking' },
  { type: 'CreditCard', class: 'Liability', trackedBy: 'Transactions', countsAsSaving: false, placeholder: 'e.g. Visa' },
  { type: 'Savings', class: 'Asset', trackedBy: 'Transactions', countsAsSaving: true, placeholder: 'e.g. High-yield savings' },
  { type: 'Cash', class: 'Asset', trackedBy: 'Transactions', countsAsSaving: false, placeholder: 'e.g. Wallet' },
  { type: 'PaymentApp', class: 'Asset', trackedBy: 'Transactions', countsAsSaving: false, placeholder: 'e.g. Venmo' },
  { type: 'Brokerage', class: 'Asset', trackedBy: 'Balance', countsAsSaving: true, placeholder: 'e.g. Robinhood' },
  { type: 'Retirement', class: 'Asset', trackedBy: 'Balance', countsAsSaving: true, placeholder: 'e.g. 401k' },
  { type: 'Other', class: null, trackedBy: 'Transactions', countsAsSaving: false, placeholder: 'Name it' },
]

/** The type line under an account's name, such as "Savings · Chase", without the type when the name already says it */
export function accountKind(a: Account): string {
  const type = typeLabel(a.type)
  return [type.toLowerCase() !== a.name.trim().toLowerCase() && type, a.institution, a.archived && 'archived']
    .filter(Boolean)
    .join(' · ')
}

export const mask = (a: Account) => (a.lastFour ? `••${a.lastFour}` : '')
