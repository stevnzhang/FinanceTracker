import { useState, type ReactNode } from 'react'
import { Icon } from '../../design/Icon'
import { shortDay } from '../../design/dates'
import { Money } from '../../design/Money'
import { TAG_DASHED, TAG_WARNING } from '../../design/patterns'
import { AccountPicker } from './AccountPicker'
import type { Preview, PreviewFile } from './useImport'

type CheckStepProps = { preview: Preview; today: string; busy: boolean; onAccount: (file: PreviewFile, accountId: string) => void }

/** One collapsible section per file, listing what will come in; rows are tagged only when unusual */
export function CheckStep({ preview, today, busy, onAccount }: CheckStepProps) {
  return (
    <div className="flex flex-col gap-3">
      {preview.files.map((f) =>
        f.status === 'Ready' ? (
          <FileSection
            key={f.fileName}
            file={f}
            today={today}
            account={<AccountPicker accounts={preview.accounts} value={f.accountId ?? ''} disabled={busy} align="end" onChange={(id) => onAccount(f, id)} />}
          />
        ) : (
          <FileProblem key={f.fileName} file={f} />
        ),
      )}
    </div>
  )
}

function FileSection({ file, today, account }: { file: PreviewFile; today: string; account: ReactNode }) {
  const [open, setOpen] = useState(true)

  return (
    <section aria-label={file.fileName} className="shrink-0 rounded-lg border border-border">
      <div className="flex items-center gap-1 pr-2">
        <button
          type="button"
          aria-expanded={open}
          onClick={() => setOpen(!open)}
          className="flex h-13 min-w-0 flex-1 cursor-pointer items-center gap-3 rounded-lg px-3.5 text-left hover:bg-surface-hover"
        >
          <Icon name="chevronRight" size={16} className={'text-text-muted ' + (open ? 'rotate-90' : '')} />
          <span className="min-w-0 flex-1 truncate text-body text-text-muted">{file.fileName}</span>
          <span className="shrink-0 text-label text-text-secondary">{file.toImport} to import</span>
        </button>
        <span className="w-56 shrink-0 font-semibold">{account}</span>
      </div>
      {open && (
        <div className="flex flex-col border-t border-border">
          {(file.rows ?? []).map((r) => {
            const skipped = r.tag === 'AlreadyImported'
            return (
              <div
                key={r.line}
                className="grid h-11 grid-cols-import-rows items-center gap-x-3 border-b border-divider px-3.5 text-label last:border-0"
              >
                <span className="text-text-muted">{shortDay(r.date, today)}</span>
                <span className={'truncate font-mono text-caption ' + (skipped ? 'text-text-muted' : '')}>{r.description}</span>
                <span>
                  {r.tag === 'PossibleDuplicate' && <span className={TAG_WARNING}>Possible duplicate</span>}
                  {skipped && <span className={TAG_DASHED}>Already imported</span>}
                </span>
                <Money
                  amount={r.amount}
                  signed={!skipped}
                  className={'text-right font-semibold ' + (skipped ? 'text-text-muted line-through' : '')}
                />
              </div>
            )
          })}
        </div>
      )}
    </section>
  )
}

/** A file that could not be read, with the reason */
function FileProblem({ file }: { file: PreviewFile }) {
  return (
    <section aria-label={file.fileName} className="flex shrink-0 flex-col gap-0.5 rounded-lg border border-border px-3.5 py-3">
      <span className="truncate text-body font-semibold">{file.fileName}</span>
      <span role="alert" className="text-label text-warning">
        {file.error ?? 'Could not read this file.'}
      </span>
    </section>
  )
}
