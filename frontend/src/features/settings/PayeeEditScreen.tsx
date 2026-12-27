import { useState } from 'react'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { FullScreen } from '../../design/FullScreen'
import { Input } from '../../design/Input'
import { iconOf } from '../../design/icons'
import { BANK_NAME_CHIP, LIST_CARD, SETTINGS_ROW } from '../../design/patterns'
import { CategoryGrid } from '../quick-add/CategoryGrid'
import { useAttempt, type Category } from './useCategorySettings'
import type { Payee } from './usePayeeSettings'

type Props = {
  payee: Payee
  choices: Category[]
  /** Saves the name and usual category, or asks to merge when the name is another payee's */
  onSave: (name: string, categoryId: string | null) => Promise<void>
  onMerge: () => void
  onRemove: () => void
  onClose: () => void
}

/** Phone: a payee on its own screen with Cancel and Save, like a category; Merge and Delete act at once */
export function PayeeEditScreen({ payee: p, choices, onSave, onMerge, onRemove, onClose }: Props) {
  const [name, setName] = useState(p.name)
  const [categoryId, setCategoryId] = useState(p.defaultCategoryId)
  const { attempt, problem, busy } = useAttempt()
  const category = choices.find((c) => c.id === categoryId)
  const live = (kind: Category['kind']) => choices.filter((c) => c.kind === kind && !c.archived)
  const changed = name.trim() !== '' && (name.trim() !== p.name || categoryId !== p.defaultCategoryId)

  return (
    <FullScreen
      open
      title="Payee"
      onCancel={onClose}
      action={
        <Button variant="quiet" disabled={!changed || busy} onClick={() => void attempt(() => onSave(name.trim(), categoryId))}>
          Save
        </Button>
      }
    >
      <div className="flex flex-col gap-4">
        {problem && (
          <p role="alert" className="text-label text-warning">
            {problem}
          </p>
        )}
        <div className="flex items-center gap-3">
          <CategoryIcon icon={category ? iconOf(category) : 'unknown'} kind={category ? undefined : 'unknown'} selected={!!category} size="picker" />
          <Input aria-label="Payee name" value={name} onChange={(e) => setName(e.target.value)} className="flex-1" />
        </div>
        {p.bankNames.length > 0 && (
          <div className="flex flex-col gap-2">
            <span className="text-label text-text-muted">Bank names it matches</span>
            <span className="flex flex-wrap gap-1.5">
              {p.bankNames.map((b) => (
                <span key={b} className={BANK_NAME_CHIP}>
                  {b}
                </span>
              ))}
            </span>
          </div>
        )}
        <CategoryGrid
          groups={[
            { label: 'Spending', categories: live('Expense') },
            { label: 'Income', income: true, categories: live('Income') },
            { label: 'Not spending', categories: live('Transfer') },
          ]}
          value={categoryId}
          onChange={setCategoryId}
          hint="Applies from now on"
        />
        <div className={LIST_CARD}>
          <button type="button" onClick={onMerge} className={SETTINGS_ROW + ' w-full cursor-pointer text-left'}>
            <span>Merge into another payee</span>
            <span aria-hidden="true" className="text-title text-chevron">
              ›
            </span>
          </button>
        </div>
        <Button variant="danger" className="w-full" onClick={onRemove}>
          Delete payee
        </Button>
      </div>
    </FullScreen>
  )
}
