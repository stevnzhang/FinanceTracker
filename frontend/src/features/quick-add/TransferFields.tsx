import { CategoryIcon } from '../../design/CategoryIcon'
import { Icon } from '../../design/Icon'
import { Picker, type PickerOption } from '../../design/Picker'

type TransferFieldsProps = {
  options: PickerOption<string>[]
  from: PickerOption<string> | undefined
  to: PickerOption<string> | undefined
  onFrom: (id: string) => void
  onTo: (id: string) => void
  /** Missing while either side has no account yet */
  onSwap?: () => void
}

/** From and To: one card of two rows, with a round swap button on its right edge */
export function TransferFields({ options, from, to, onFrom, onTo, onSwap }: TransferFieldsProps) {
  const same = from !== undefined && from.value === to?.value
  const sides = [
    { label: 'From', title: 'Move from', choice: from, onChange: onFrom },
    { label: 'To', title: 'Move to', choice: to, onChange: onTo },
  ]

  return (
    <div className="flex flex-col gap-2">
      <div className={'relative rounded-lg border bg-surface ' + (same ? 'border-warning' : 'border-border-control')}>
        {sides.map((s, i) => (
          <Picker key={s.label} title={s.title} options={options} value={s.choice?.value ?? null} onChange={s.onChange}>
            {(trigger) => (
              <button
                type="button"
                aria-label={`${s.label}: ${s.choice?.label ?? 'choose an account'}`}
                {...trigger}
                className={
                  'flex h-17 w-full cursor-pointer items-center gap-3 px-3.5 text-left md:h-14 md:gap-2.5 md:px-3 md:hover:bg-surface-hover ' +
                  (i === 0 ? 'rounded-t-lg border-b border-divider' : 'rounded-b-lg')
                }
              >
                <span className="w-10 shrink-0 text-label font-medium text-text-muted">{s.label}</span>
                {s.choice?.icon && <CategoryIcon icon={s.choice.icon} size="menu" />}
                <span className="flex min-w-0 flex-1 flex-col gap-0.5 pr-13 md:pr-10">
                  <span className="truncate text-body font-medium">{s.choice?.label ?? 'Choose'}</span>
                  <span className="truncate text-caption text-text-muted">{s.choice?.detail}</span>
                </span>
                <span aria-hidden="true" className="text-title text-chevron md:hidden">
                  ›
                </span>
              </button>
            )}
          </Picker>
        ))}
        <button
          type="button"
          aria-label="Swap the accounts"
          onClick={onSwap}
          disabled={!onSwap}
          className="absolute top-1/2 right-10 flex size-touch -translate-y-1/2 cursor-pointer items-center justify-center rounded-full border border-border-control bg-surface text-text-secondary disabled:cursor-not-allowed disabled:text-text-faint md:right-3 md:size-8"
        >
          <Icon name="swap" size={18} />
        </button>
      </div>
      {same && <span className="text-caption text-warning">Pick two different accounts</span>}
    </div>
  )
}
