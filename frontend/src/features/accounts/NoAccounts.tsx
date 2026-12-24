import { useState } from 'react'
import { Button } from '../../design/Button'
import { EmptyCard } from '../../design/EmptyCard'
import { Icon } from '../../design/Icon'
import { AddAccountDialog } from './AddAccountDialog'

/** An empty page before there is any account: importing and adding transactions both need one first */
export function NoAccounts({ text, onAdded }: { text: string; onAdded?: (id: string) => void }) {
  const [adding, setAdding] = useState(false)
  return (
    <>
      <EmptyCard text={text}>
        <Button onClick={() => setAdding(true)}>
          <Icon name="plus" size={18} />
          Add account
        </Button>
      </EmptyCard>
      <AddAccountDialog open={adding} onClose={() => setAdding(false)} onAdded={(id) => onAdded?.(id)} />
    </>
  )
}
