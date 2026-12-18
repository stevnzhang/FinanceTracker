import { Icon } from '../../design/Icon'
import type { ImportResult } from './useImport'

/** What came in: each account's count, then what waits in the Inbox, what joined your own entries and what was left out */
export function DoneStep({ result }: { result: ImportResult }) {
  const perAccount = new Map<string, number>()
  result.batches.forEach((b) => perAccount.set(b.accountName, (perAccount.get(b.accountName) ?? 0) + b.added))
  const row = 'flex h-9 items-center justify-between text-body'

  return (
    <div className="flex flex-col items-center gap-5 py-2">
      <span aria-hidden="true" className="flex size-13 items-center justify-center rounded-full bg-accent-tint text-accent">
        <Icon name="check" size={22} />
      </span>
      <div className="flex w-80 flex-col">
        {[...perAccount].map(([name, added]) => (
          <div key={name} className={row}>
            <span>{name}</span>
            <span className="font-semibold">{added}</span>
          </div>
        ))}
        <div className={row + ' border-t border-divider'}>
          <span>To review in Inbox</span>
          <span className="font-semibold">{result.toReview}</span>
        </div>
        {result.merged > 0 && (
          <div className={row}>
            <span>Merged with yours</span>
            <span className="font-semibold">{result.merged}</span>
          </div>
        )}
        <div className={row + ' text-text-muted'}>
          <span>Already imported</span>
          <span className="font-semibold">{result.alreadyImported}</span>
        </div>
      </div>
    </div>
  )
}
