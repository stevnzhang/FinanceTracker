import type { InputHTMLAttributes } from 'react'
import { finishedAmount, typedAmount } from './amount'

type AmountInputProps = Omit<InputHTMLAttributes<HTMLInputElement>, 'value' | 'onChange'> & {
  value: string
  onChange: (value: string) => void
  /** Shown before the dollar sign: − for money out, + for money in, nothing for transfers */
  sign?: '−' | '+' | ''
}

/** The large amount field of entry forms; the sign comes from the form, so only digits are typed */
export function AmountInput({ value, onChange, sign = '', onBlur, className, ...props }: AmountInputProps) {
  return (
    <div
      className={
        'flex h-19 items-center gap-1 rounded-lg border border-border-control bg-surface px-4 text-figure ' +
        'focus-within:border-2 focus-within:border-accent md:h-15 md:rounded-md ' +
        (className ?? '')
      }
    >
      <span aria-hidden="true" className="font-semibold text-text-faint">
        {sign}$
      </span>
      <input
        inputMode="decimal"
        autoComplete="off"
        placeholder="0.00"
        value={value}
        onChange={(e) => onChange(typedAmount(e.target.value))}
        onBlur={(e) => {
          onChange(finishedAmount(value))
          onBlur?.(e)
        }}
        className="h-full w-0 flex-1 bg-transparent font-bold outline-none md:font-semibold"
        {...props}
      />
    </div>
  )
}
