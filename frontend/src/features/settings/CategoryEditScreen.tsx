import { useState } from 'react'
import { amountValue } from '../../design/amount'
import { AmountInput } from '../../design/AmountInput'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { Checkbox } from '../../design/Checkbox'
import { FullScreen } from '../../design/FullScreen'
import { Input } from '../../design/Input'
import { Money } from '../../design/Money'
import { iconOf, type IconName } from '../../design/icons'
import { LIST_CARD, SETTINGS_ROW } from '../../design/patterns'
import { useToast } from '../../design/useToast'
import { useCurrentLimits, useSetLimit } from '../budgets/useLimits'
import { IconChoices, type Run } from './CategoryParts'
import { useAttempt, useCategoryActions, type Category } from './useCategorySettings'

type Props = {
  /** The category to edit, or the kind of a new one */
  category: Category | { kind: 'Expense' | 'Income' }
  run: Run
  onMerge: (c: Category) => void
  onClose: () => void
}

/** Phone: a category on its own screen with Cancel and Save; Merge and Archive act at once */
export function CategoryEditScreen({ category, run, onMerge, onClose }: Props) {
  const actions = useCategoryActions()
  const toast = useToast()
  const existing = 'id' in category ? category : null
  const [name, setName] = useState(existing?.name ?? '')
  const [icon, setIcon] = useState<IconName>(existing ? iconOf(existing) : category.kind === 'Income' ? 'plus-circle' : 'misc')
  const [fixed, setFixed] = useState(existing?.isFixed ?? false)
  const { attempt, problem, busy } = useAttempt()
  const { limits, usualOf } = useCurrentLimits()
  const setLimit = useSetLimit()
  // Null until typed in, so limits that are still loading are never overwritten
  const [typedLimit, setTypedLimit] = useState<string | null>(null)
  const limit = existing ? (limits?.get(existing.id) ?? null) : null
  const limitText = typedLimit ?? limit?.toFixed(2) ?? ''
  const nextLimit = limitText === '' ? null : amountValue(limitText)
  const limitInvalid = limitText !== '' && nextLimit === null
  const limitChanged = typedLimit !== null && !limitInvalid && nextLimit !== limit
  const usual = existing ? usualOf(existing.id, existing.isFixed) : null
  const detailsChanged = existing !== null && (name.trim() !== existing.name || icon !== existing.icon || fixed !== existing.isFixed)
  const changed = existing ? (detailsChanged || limitChanged) && !limitInvalid : name.trim() !== ''

  const save = async () => {
    const next = { name: name.trim(), icon, isFixed: fixed }
    if (!next.name) return
    if (!existing) {
      if (await attempt(() => actions.create(next.name, icon, category.kind as 'Expense' | 'Income'))) onClose()
      return
    }
    let undoLimit: (() => Promise<void>) | undefined
    const saved = await attempt(async () => {
      if (detailsChanged) await actions.update(existing, next)
      if (limitChanged) undoLimit = await setLimit(existing.id, nextLimit)
    })
    if (!saved) return
    onClose()
    toast(`Saved ${next.name}`, () =>
      void run(async () => {
        if (detailsChanged) await actions.update(existing, {})
        await undoLimit?.()
      }),
    )
  }
  const archive = async () => {
    if (!existing) return
    if (await attempt(() => actions.archive(existing.id))) {
      onClose()
      toast(`${existing.name} archived`, () => void run(() => actions.restore(existing.id)))
    }
  }

  return (
    <FullScreen
      open
      title={existing ? 'Category' : 'New category'}
      onCancel={onClose}
      action={
        <Button variant="quiet" disabled={!changed || busy} onClick={() => void save()}>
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
          <CategoryIcon icon={icon} selected size="picker" />
          <Input aria-label="Category name" placeholder="Name, e.g. Coffee" value={name} onChange={(e) => setName(e.target.value)} className="flex-1" />
        </div>
        <div className="flex flex-col gap-2.5 rounded-lg border border-border bg-surface p-3.5">
          <span className="text-label text-text-muted">Icon</span>
          <IconChoices value={icon} onPick={setIcon} />
        </div>
        {existing?.kind === 'Expense' && (
          <label className="flex flex-col gap-1.5">
            <span className="px-1 text-label text-text-muted">Monthly limit</span>
            <AmountInput size="field" placeholder="No limit" value={limitText} onChange={setTypedLimit} disabled={!limits} />
            {usual !== null && usual > 0 && (
              <span className="px-1 text-label text-text-muted">
                Usually <Money amount={usual} /> a month
              </span>
            )}
          </label>
        )}
        {category.kind === 'Expense' && (
          <label className={LIST_CARD + ' ' + SETTINGS_ROW + ' cursor-pointer'}>
            <span>Fixed cost</span>
            <Checkbox checked={fixed} onChange={setFixed} />
          </label>
        )}
        {existing && (
          <div className="flex flex-col gap-2">
            <div className={LIST_CARD}>
              <button type="button" onClick={() => onMerge(existing)} className={SETTINGS_ROW + ' w-full cursor-pointer text-left'}>
                <span>Merge into another category</span>
                <span aria-hidden="true" className="text-title text-chevron">
                  ›
                </span>
              </button>
            </div>
            <Button variant="warning" className="mt-2 w-full" onClick={() => void archive()}>
              Archive category
            </Button>
            <span className="px-1 text-label text-text-muted">Archiving hides it from pickers. Past transactions keep it.</span>
          </div>
        )}
      </div>
    </FullScreen>
  )
}
