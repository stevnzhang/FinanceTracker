import type { InputHTMLAttributes } from 'react'
import { Icon } from './Icon'

type CheckboxProps = Omit<InputHTMLAttributes<HTMLInputElement>, 'type' | 'checked' | 'onChange'> & {
  checked: boolean
  onChange: (checked: boolean) => void
}

/** Our own 18px box over the browser's checkbox, so keys and labels still work; place it inside a label */
export function Checkbox({ checked, onChange, className, ...props }: CheckboxProps) {
  return (
    <span className={`relative inline-flex size-4.5 shrink-0 ${className ?? ''}`}>
      <input
        type="checkbox"
        checked={checked}
        onChange={(e) => onChange(e.target.checked)}
        className="peer absolute inset-0 m-0 cursor-pointer opacity-0 disabled:cursor-not-allowed"
        {...props}
      />
      <span
        aria-hidden="true"
        className={
          'pointer-events-none flex size-full items-center justify-center rounded-sm border-2 text-on-accent ' +
          'peer-focus-visible:outline-2 peer-focus-visible:outline-offset-2 peer-focus-visible:outline-accent ' +
          (checked
            ? 'border-accent bg-accent peer-disabled:border-accent-soft peer-disabled:bg-accent-soft'
            : 'border-text-muted bg-surface peer-disabled:border-text-faint peer-disabled:bg-surface-subtle')
        }
      >
        {checked && <Icon name="check" size={16} />}
      </span>
    </span>
  )
}
