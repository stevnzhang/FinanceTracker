import { CategoryGrid } from '../../features/quick-add/CategoryGrid'
import type { Category } from '../../features/quick-add/useQuickAddData'
import { CategoryIcon } from '../CategoryIcon'
import { SegmentedControl } from '../SegmentedControl'
import { Section, Labelled } from './parts'
import { useState } from 'react'

const sampleCategory = (name: string, icon: string, kind: Category['kind']): Category => ({
  id: name, name, icon, kind, isFixed: false, role: null, archived: false, mergedIntoId: null, usedThisYear: 0,
})
const INCOME = [sampleCategory('Paycheck', 'paycheck', 'Income'), sampleCategory('Interest', 'percent', 'Income'), sampleCategory('Rewards', 'rewards', 'Income')]
const SPENDING = ['Groceries', 'Restaurants', 'Rent', 'Shopping', 'Travel', 'Health', 'Gifts', 'Misc'].map((n) =>
  sampleCategory(n, n.toLowerCase(), 'Expense'),
)

export function CategoriesSection() {
  return (
    <Section
      id="categories"
      title="Categories"
      note="Every category has an icon in a round circle. Pickers are grids of circles with the full name below, 4 to a row everywhere; long names wrap, never cut off. Received lists Income first, each group under a quiet label and a rule."
    >
      <div className="flex flex-wrap items-center gap-4">
        <Labelled label="Spending">
          <CategoryIcon icon="groceries" />
        </Labelled>
        <Labelled label="Income">
          <CategoryIcon icon="paycheck" kind="income" />
        </Labelled>
        <Labelled label="Transfer">
          <CategoryIcon icon="misc" kind="transfer" />
        </Labelled>
        <Labelled label="No category yet">
          <CategoryIcon icon="unknown" kind="unknown" />
        </Labelled>
        <Labelled label="Grid 44">
          <CategoryIcon icon="restaurants" size="grid" />
        </Labelled>
        <Labelled label="Picker 46">
          <CategoryIcon icon="restaurants" size="picker" />
        </Labelled>
        <Labelled label="Selected">
          <CategoryIcon icon="restaurants" size="picker" selected />
        </Labelled>
        <Labelled label="Menu">
          <CategoryIcon icon="bank" size="menu" />
        </Labelled>
      </div>
      <CategoryPickerDemo />
    </Section>
  )
}

function CategoryPickerDemo() {
  const [value, setValue] = useState<string | null>('Misc')
  const [received, setReceived] = useState(true)
  const groups = received
    ? [
        { label: 'Income', income: true, categories: INCOME },
        { label: 'Spending', hint: 'Refunds and paybacks', categories: SPENDING },
      ]
    : [{ label: 'Spending', categories: SPENDING }]

  return (
    <div className="flex flex-col gap-3 rounded-lg border border-border p-4">
      <SegmentedControl
        label="Kind"
        options={[
          { value: 'out', label: 'Spent' },
          { value: 'in', label: 'Received' },
        ]}
        value={received ? 'in' : 'out'}
        onChange={(v) => setReceived(v === 'in')}
      />
      <CategoryGrid groups={groups} value={value} onChange={setValue} />
    </div>
  )
}
