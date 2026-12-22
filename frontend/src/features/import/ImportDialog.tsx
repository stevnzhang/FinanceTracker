import { useState } from 'react'
import { useNavigate } from 'react-router'
import { Button } from '../../design/Button'
import { Dialog } from '../../design/Dialog'
import { useToday } from '../ledger/useLedger'
import { CheckStep } from './CheckStep'
import { ColumnStep } from './ColumnStep'
import { inAccount, isComplete, sharedName, startingDraft, withMapping, type ColumnDraft } from './columnDraft'
import { DoneStep } from './DoneStep'
import { PickStep } from './PickStep'
import { useImportActions, type FileMapping, type ImportResult, type Preview } from './useImport'

/** Pick CSV files, match columns the first time, check what comes in, import. Mount it to open it */
export function ImportDialog({ onClose }: { onClose: () => void }) {
  const actions = useImportActions()
  const navigate = useNavigate()
  const today = useToday()
  const [files, setFiles] = useState<File[]>([])
  const [mappings, setMappings] = useState<FileMapping[]>([])
  const [preview, setPreview] = useState<Preview | null>(null)
  const [draft, setDraft] = useState<ColumnDraft | null>(null)
  const [result, setResult] = useState<ImportResult | null>(null)
  const [busy, setBusy] = useState(false)
  const [problem, setProblem] = useState<string | null>(null)

  const pending = preview?.files.find((f) => f.status === 'NeedsColumns')
  const ready = preview?.files.filter((f) => f.status === 'Ready') ?? []
  const toImport = ready.reduce((sum, f) => sum + f.toImport, 0)
  const step = result ? 'done' : !preview ? 'pick' : pending && draft ? 'columns' : 'check'
  const added = result?.batches.reduce((sum, b) => sum + b.added, 0) ?? 0

  /** Runs a call, keeping the user's place and showing what went wrong */
  const attempt = async (call: () => Promise<void>) => {
    setBusy(true)
    setProblem(null)
    try {
      await call()
    } catch (error) {
      setProblem((error as Error).message)
    } finally {
      setBusy(false)
    }
  }

  const check = async (chosen: File[], matched: FileMapping[]) => {
    const next = await actions.preview(chosen, matched)
    const needs = next.files.find((f) => f.status === 'NeedsColumns')
    setFiles(chosen)
    setMappings(matched)
    setPreview(next)
    setDraft(needs ? startingDraft(needs) : null)
  }

  const choose = (picked: File[]) => {
    const csv = picked.filter((f) => f.name.toLowerCase().endsWith('.csv'))
    if (csv.length === 0) return setProblem('Choose CSV files.')
    const shared = sharedName(csv)
    if (shared) return setProblem(`Two files are named ${shared}. Import them one at a time.`)
    void attempt(() => check(csv, []))
  }

  const back = () => {
    setPreview(null)
    setDraft(null)
    setFiles([])
    setMappings([])
    setProblem(null)
  }

  const next = () => {
    if (!pending?.columns || !draft) return
    const mapping: FileMapping = {
      fileName: pending.fileName,
      accountId: draft.accountId,
      roles: draft.roles,
      purchasesPositive: draft.purchasesPositive,
      dateLayout: pending.columns.mapping.dateLayout,
      saveFormat: draft.save,
    }
    void attempt(() => check(files, withMapping(mappings, mapping)))
  }

  const start = () => {
    const names = new Set(ready.map((f) => f.fileName))
    void attempt(async () =>
      setResult(
        await actions.start(
          files.filter((f) => names.has(f.name)),
          mappings.filter((m) => names.has(m.fileName)),
        ),
      ),
    )
  }

  const footer =
    step === 'columns' ? (
      <>
        <Button variant="secondary" onClick={back}>
          Back
        </Button>
        <Button disabled={busy || !draft || !draft.accountId || !isComplete(draft.roles)} onClick={next}>
          Continue
        </Button>
      </>
    ) : step === 'check' ? (
      <>
        <Button variant="secondary" onClick={back}>
          Back
        </Button>
        <Button disabled={busy || toImport === 0} onClick={start}>
          Import {toImport}
        </Button>
      </>
    ) : step === 'done' ? (
      <>
        <Button variant="secondary" onClick={onClose}>
          Close
        </Button>
        <Button
          onClick={() => {
            onClose()
            navigate('/inbox')
          }}
        >
          Review in Inbox
        </Button>
      </>
    ) : undefined

  return (
    <Dialog
      open
      wide
      onClose={onClose}
      title={result ? `Imported ${added} ${added === 1 ? 'transaction' : 'transactions'}` : 'Import CSV files'}
      footer={footer}
    >
      <div className="flex flex-col gap-3">
        {problem && (
          <p role="alert" className="text-label text-warning">
            {problem}
          </p>
        )}
        {step === 'pick' && <PickStep onFiles={choose} busy={busy} />}
        {step === 'columns' && pending && draft && preview && (
          <ColumnStep key={pending.fileName} file={pending} accounts={preview.accounts} draft={draft} onChange={setDraft} />
        )}
        {step === 'check' && preview && (
          <CheckStep
            preview={preview}
            today={today}
            busy={busy}
            onAccount={(file, accountId) => void attempt(() => check(files, inAccount(file, accountId, mappings)))}
          />
        )}
        {step === 'done' && result && <DoneStep result={result} />}
      </div>
    </Dialog>
  )
}
