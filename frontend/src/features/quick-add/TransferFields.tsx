import { CategoryIcon } from '../../design/CategoryIcon'
import { Icon } from '../../design/Icon'
import { DROPDOWN_BUTTON } from '../../design/Menu'
import { Picker, type PickerOption } from '../../design/Picker'

type TransferFieldsProps = {
  options: PickerOption<string>[]
  from: PickerOption<string> | undefined
  to: PickerOption<string> | undefined
  onFrom: (id: string) => void
  onTo: (id: string) => void
  /** Missing while either side has no account yet */
  onSwap?: () => void
  desktop: boolean
}

/** From and To: two dropdowns with a swap button on desktop; one card of two rows on phone */
export function TransferFields({ options, from, to, onFrom, onTo, onSwap, desktop }: TransferFieldsProps) {
  const same = from !== undefined && from.value === to?.value
  const sides = [
    { label: 'From', title: 'Move from', choice: from, onChange: onFrom },
    { label: 'To', title: 'Move to', choice: to, onChange: onTo },
  ]
  const swap = (className: string) => (
    <button
      type="button"
      aria-label="Swap the accounts"
      onClick={onSwap}
      disabled={!onSwap}
      className={`flex cursor-pointer items-center justify-center border border-border-control bg-surface text-text-secondary disabled:cursor-not-allowed disabled:text-text-faint ${className}`}
    >
      <Icon name={desktop ? 'transfer' : 'swap'} size={18} />
    </button>
  )

  return (
    <div className="flex flex-col gap-2">
      {desktop ? (
        <div className="flex items-start gap-1.5">
          {sides.map((s, i) => (
            <div key={s.label} className="contents">
              {i === 1 && swap('mt-6 h-11 w-9 shrink-0 rounded-md')}
              <div className="flex min-w-0 flex-1 flex-col gap-1.5 text-label text-text-muted">
                <span className="font-medium">{s.label}</span>
                <Picker title={s.title} options={options} value={s.choice?.value ?? null} onChange={s.onChange} align={i ? 'end' : 'start'}>
                  {(trigger) => (
                    <button
                      type="button"
                      aria-label={`${s.label}: ${s.choice?.label ?? 'choose an account'}`}
                      {...trigger}
                      className={DROPDOWN_BUTTON + (same && i === 1 ? ' border-warning' : '')}
                    >
                      {s.choice?.icon && <CategoryIcon icon={s.choice.icon} size="menu" />}
                      <span className="min-w-0 flex-1 truncate">{s.choice?.label ?? 'Choose'}</span>
                      <span aria-hidden="true" className="text-caption text-text-faint">
                        ▾
                      </span>
                    </button>
                  )}
                </Picker>
                <span className="text-caption">{s.choice?.detail}</span>
              </div>
            </div>
          ))}
        </div>
      ) : (
        <div className={'relative rounded-lg border bg-surface ' + (same ? 'border-warning' : 'border-border-control')}>
          {sides.map((s, i) => (
            <Picker key={s.label} title={s.title} options={options} value={s.choice?.value ?? null} onChange={s.onChange}>
              {(trigger) => (
                <button
                  type="button"
                  aria-label={`${s.label}: ${s.choice?.label ?? 'choose an account'}`}
                  {...trigger}
                  className={
                    'flex h-17 w-full cursor-pointer items-center gap-3 px-3.5 text-left ' + (i === 0 ? 'border-b border-divider' : '')
                  }
                >
                  <span className="w-10 shrink-0 text-label font-medium text-text-muted">{s.label}</span>
                  {s.choice?.icon && <CategoryIcon icon={s.choice.icon} />}
                  <span className="flex min-w-0 flex-1 flex-col gap-0.5 pr-13">
                    <span className="truncate text-body font-medium">{s.choice?.label ?? 'Choose'}</span>
                    <span className="truncate text-caption text-text-muted">{s.choice?.detail}</span>
                  </span>
                  <span aria-hidden="true" className="text-title text-chevron">
                    ›
                  </span>
                </button>
              )}
            </Picker>
          ))}
          {swap('absolute top-1/2 right-10 size-touch -translate-y-1/2 rounded-full')}
        </div>
      )}
      {same && <span className="text-caption text-warning">Pick two different accounts</span>}
    </div>
  )
}
