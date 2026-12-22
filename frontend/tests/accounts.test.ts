import assert from 'node:assert/strict'
import { test } from 'node:test'
import { useRecentTransactions } from '../src/features/accounts/useAccountData'
import { runHook, sent, serve } from './setup'

test("an account's recent activity is its latest 5 transactions, newest first, from one short request", async () => {
  const { queryClient } = runHook(() => useRecentTransactions('visa', '2027-01-25'))
  // Newest day first, and each day in the order it happened, as the server sends them
  const items = [
    ...['a', 'b'].map((id) => ({ id, date: '2027-01-25' })),
    ...['c', 'd', 'e', 'f'].map((id) => ({ id, date: '2027-01-22' })),
  ]
  serve(() => ({ items }))

  const recent = (await queryClient.getQueryCache().getAll()[0].fetch()) as { id: string }[]

  assert.deepEqual(recent.map((t) => t.id), ['b', 'a', 'f', 'e', 'd'])
  assert.equal(sent.length, 1)
  assert.equal(sent[0].query.get('to'), '2027-01-25')
  assert.equal(sent[0].query.get('limit'), '50')
})
