import { Button } from './Button'
import { Icon } from './Icon'

type LoadErrorProps = {
  onRetry: () => void
  /** True while the retry is under way */
  busy?: boolean
  message?: string
  className?: string
}

/** A section that failed to load, in plain words, with a button that asks again for just that section */
export function LoadError({ onRetry, busy = false, message = "Couldn't reach Finance.", className }: LoadErrorProps) {
  return (
    <div role="alert" className={`flex flex-wrap items-center gap-x-3 gap-y-1 ${className ?? ''}`}>
      <span className="text-body text-warning">{message}</span>
      <Button variant="quiet" size="small" disabled={busy} onClick={onRetry}>
        <Icon name="retry" size={16} />
        {busy ? 'Trying…' : 'Try again'}
      </Button>
    </div>
  )
}
