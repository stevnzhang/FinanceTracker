import type { Category } from '../quick-add/useQuickAddData'

/** How a category's icon is colored: green for income, grey for what is neither income nor spending */
export const iconKind = (c: Category | undefined) => (c?.kind === 'Income' ? 'income' : c?.kind === 'Transfer' ? 'transfer' : 'expense')
