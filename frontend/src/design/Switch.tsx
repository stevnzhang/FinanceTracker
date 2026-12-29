import type { InputHTMLAttributes } from 'react'

type SwitchProps = Omit<InputHTMLAttributes<HTMLInputElement>, 'type' | 'role' | 'checked' | 'onChange'> & {
  checked: boolean
  onChange: (checked: boolean) => void
}

/** On or off at the end of a row; like Checkbox, the browser's own box sits under it, so place it inside a label */
export function Switch({ checked, onChange, className, ...props }: SwitchProps) {
  return (
    <span className={`relative inline-flex h-6 w-10 shrink-0 ${className ?? ''}`}>
      <input
        type="checkbox"
        role="switch"
        checked={checked}
        onChange={(e) => onChange(e.target.checked)}
        className="peer absolute inset-0 m-0 cursor-pointer opacity-0"
        {...props}
      />
      <span
        aria-hidden="true"
        className={
          'pointer-events-none flex size-full items-center rounded-full p-0.5 transition-colors ' +
          'peer-focus-visible:outline-2 peer-focus-visible:outline-offset-2 peer-focus-visible:outline-accent ' +
          (checked ? 'bg-accent' : 'bg-text-faint')
        }
      >
        <span className={'size-5 rounded-full bg-surface transition-transform ' + (checked ? 'translate-x-4' : '')} />
      </span>
    </span>
  )
}
