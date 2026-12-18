import { useRef, useState, type DragEvent } from 'react'
import { Button } from '../../design/Button'
import { Icon } from '../../design/Icon'
import { DROP_ZONE, DROP_ZONE_OVER } from '../../design/patterns'

/** Where CSV files are dropped or chosen */
export function PickStep({ onFiles, busy }: { onFiles: (files: File[]) => void; busy: boolean }) {
  const input = useRef<HTMLInputElement>(null)
  const [over, setOver] = useState(false)

  const drop = (e: DragEvent) => {
    e.preventDefault()
    setOver(false)
    if (!busy) onFiles(Array.from(e.dataTransfer.files))
  }

  return (
    <div
      onDragOver={(e) => {
        e.preventDefault()
        setOver(true)
      }}
      onDragLeave={() => setOver(false)}
      onDrop={drop}
      className={DROP_ZONE + (over ? ' ' + DROP_ZONE_OVER : '')}
    >
      <Icon name="upload" size={22} className="text-text-muted" />
      <span className="text-body font-medium">Drop CSV files here</span>
      <Button variant="secondary" disabled={busy} onClick={() => input.current?.click()}>
        Choose files
      </Button>
      <input
        ref={input}
        type="file"
        multiple
        accept=".csv"
        hidden
        onChange={(e) => {
          onFiles(Array.from(e.target.files ?? []))
          // Lets the same files be chosen again
          e.target.value = ''
        }}
      />
    </div>
  )
}
