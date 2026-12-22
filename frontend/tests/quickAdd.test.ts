import assert from 'node:assert/strict'
import { test } from 'node:test'
import { runUndo } from '../src/design/useToast'
import { entryIds, useQuickAddActions } from '../src/features/quick-add/useQuickAddData'
import { runHook, sent, serve } from './setup'

const entry = { accountId: 'visa', date: '2027-01-10', amount: -12, payeeId: null, payeeName: 'Bistro', categoryId: 'restaurants', notes: null }

test('saving again after a lost answer sends the same ids, so nothing is added twice', async () => {
  const { result: actions } = runHook(useQuickAddActions)
  const ids = entryIds()
  const save = () => actions.addEntry(entry, ids.for('visa', -12, 'Bistro'))
  const idsSent = (path: string) => sent.filter((s) => s.path === path).map((s) => (s.body as { id: string }).id)

  let answers = 0
  serve(({ path, body }) => {
    if (path === '/api/transactions' && answers++ === 0) throw new TypeError('Failed to fetch')
    return { id: (body as { id: string }).id }
  })
  await assert.rejects(save, { message: 'Could not reach Finance.' })
  const id = await save()

  assert.deepEqual(idsSent('/api/transactions'), [id, id])
  assert.equal(new Set(idsSent('/api/payees')).size, 1)
})

test('a changed entry, or the next one after a save, gets new ids', () => {
  const ids = entryIds()
  const first = ids.for('visa', -12, 'Bistro')
  const changed = ids.for('visa', -13, 'Bistro')
  assert.notEqual(changed.entry, first.entry)
  ids.saved()
  assert.notEqual(ids.for('visa', -13, 'Bistro').entry, changed.entry)
})

test('an Undo that fails says why and stays on offer', async () => {
  const shown: string[] = []
  let tries = 0
  const undo = async () => {
    if (tries++ === 0) throw new Error('Could not reach Finance.')
  }
  const show = (message: string, again: typeof undo) => {
    shown.push(message)
    assert.equal(again, undo)
  }
  await runUndo({ message: 'Added Bistro', undo }, show)
  assert.deepEqual(shown, ["Couldn't undo: Could not reach Finance."])
  await runUndo({ message: shown[0], undo }, show)
  assert.equal(shown.length, 1)
})
