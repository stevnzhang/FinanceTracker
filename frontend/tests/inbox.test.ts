import assert from 'node:assert/strict'
import { test } from 'node:test'
import { QueryObserver } from '@tanstack/react-query'
import type { Account } from '../src/features/accounts/accountTypes'
import { renamed } from '../src/features/inbox/inboxRows'
import { inboxKeys, useInbox, useInboxActions, type InboxItem, type InboxResponse } from '../src/features/inbox/useInbox'
import type { Payee } from '../src/features/quick-add/useQuickAddData'
import { later, runHook, sent, serve, settle } from './setup'

const item = (transactionId: string) => ({ transactionId, accountId: 'checking', payeeName: transactionId }) as InboxItem
const inboxOf = (...ids: string[]) => ({ needsYou: ids.map(item), duplicates: [], merges: [], looksRight: [] }) as unknown as InboxResponse
const line = (transactionId: string) => ({ transactionId, payeeName: 'Shop', categoryId: 'misc', transferAccountId: null })

/** The Inbox page with its list loaded and kept fresh, as while it is open */
async function openInbox() {
  const page = runHook(() => {
    useInbox()
    return useInboxActions()
  })
  const { queryFn } = page.queryClient.getQueryCache().find<InboxResponse>({ queryKey: inboxKeys.list })!.options
  const list = new QueryObserver<InboxResponse>(page.queryClient, { queryKey: inboxKeys.list, queryFn })
  const close = list.subscribe(() => {})
  await settle()
  const shown = () => list.getCurrentResult().data!.needsYou.map((i) => i.transactionId)
  return { actions: page.result, toasts: page.toasts, shown, close }
}

test('a row confirmed while the list reloads does not come back', async () => {
  serve(() => inboxOf('a', 'b', 'c'))
  const { actions, shown, close } = await openInbox()

  const oldList = later<InboxResponse>()
  const secondSave = later<object>()
  serve(({ method, body }) => {
    if (method === 'GET') return oldList.promise
    return (body as { items: { transactionId: string }[] }).items[0].transactionId === 'a' ? {} : secondSave.promise
  })
  void actions.confirm([line('a')], 'Confirmed a')
  await settle()
  const second = actions.confirm([line('b')], 'Confirmed b')
  await settle()
  oldList.arrive(inboxOf('b', 'c'))
  await settle()
  assert.deepEqual(shown(), ['c'])

  serve(() => inboxOf('c'))
  secondSave.arrive({})
  await second
  assert.deepEqual(shown(), ['c'])
  close()
})

test('a row still being saved does not come back when another save finishes first', async () => {
  serve(() => inboxOf('a', 'b', 'c'))
  const { actions, shown, close } = await openInbox()

  const [firstSave, secondSave] = [later<object>(), later<object>()]
  serve(({ method, body }) => {
    if (method === 'GET') return inboxOf('a', 'c')
    return (body as { items: { transactionId: string }[] }).items[0].transactionId === 'a' ? firstSave.promise : secondSave.promise
  })
  const first = actions.confirm([line('a')], 'Confirmed a')
  const second = actions.confirm([line('b')], 'Confirmed b')
  await settle()
  secondSave.arrive({})
  await second
  await settle()
  assert.deepEqual(shown(), ['c'])

  serve(() => inboxOf('c'))
  firstSave.arrive({})
  await first
  assert.deepEqual(shown(), ['c'])
  close()
})

test('a refused save brings its row back', async () => {
  serve(() => inboxOf('a'))
  const { actions, shown, toasts, close } = await openInbox()

  serve(({ method }) => (method === 'GET' ? inboxOf('a') : Response.json({ errors: { id: ['No'] } }, { status: 400 })))
  await actions.confirm([line('a')], 'Confirmed a')

  assert.deepEqual(shown(), ['a'])
  assert.equal(toasts.length, 0)
  close()
})

for (const action of ['keep', 'separate'] as const)
  test(`a second tap on ${action} while the first is saving is ignored`, async () => {
    serve(() => inboxOf('a'))
    const { actions, toasts, close } = await openInbox()

    serve(({ method }) => (method === 'GET' ? inboxOf('a') : undefined))
    await Promise.all([actions[action]('a', 'Kept a'), actions[action]('a', 'Kept a')])

    assert.equal(sent.filter((s) => s.method === 'POST').length, 1)
    assert.equal(toasts.length, 1)
    close()
  })

test('a payee that stands for an archived account does not pick that account', () => {
  const payees = [{ id: 'p', name: 'Old savings', defaultCategoryId: null, transferAccountId: 'savings' }] as Payee[]
  const accounts = (archived: boolean) => [{ id: 'savings', archived }] as Account[]
  const row = { ...item('a'), categoryId: null, transferAccountId: null, amount: -50 } as InboxItem

  assert.equal(renamed(row, 'Old savings', payees, [], accounts(false)).transferAccountId, 'savings')
  assert.equal(renamed(row, 'Old savings', payees, [], accounts(true)).transferAccountId, null)
})
