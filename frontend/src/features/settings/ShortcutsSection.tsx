import { KEY_CHIP, SETTINGS_ROW } from '../../design/patterns'

const KEYS: [string[], string][] = [
  [['N'], 'Quick add a transaction'],
  [['/'], 'Search, on Transactions'],
  [['?'], 'Show this list'],
  [['Enter'], 'Save'],
  [['Esc'], 'Cancel or close'],
  [['G', 'H'], 'Go to Home'],
  [['G', 'T'], 'Go to Transactions'],
  [['G', 'P'], 'Go to Spending'],
  [['G', 'B'], 'Go to Budget'],
  [['G', 'R'], 'Go to Recurring'],
  [['G', 'I'], 'Go to Inbox'],
  [['G', 'A'], 'Go to Accounts'],
  [['G', 'S'], 'Go to Settings'],
]

export function ShortcutsSection() {
  return (
    <>
      {KEYS.map(([keys, what]) => (
        <div key={what} className={SETTINGS_ROW}>
          <span className="text-text-muted">{what}</span>
          <span className="flex items-center gap-1.5 text-caption text-text-muted">
            {keys.map((k, i) => (
              <span key={k} className="flex items-center gap-1.5">
                {i > 0 && 'then'}
                <kbd className={KEY_CHIP}>{k}</kbd>
              </span>
            ))}
          </span>
        </div>
      ))}
    </>
  )
}
