import assert from 'node:assert/strict'
import { test } from 'node:test'
import { api } from '../src/app/apiClient'
import { checked } from '../src/features/ledger/apiResult'
import { serve } from './setup'

const load = async () => checked(await api.GET('/api/inbox'))

test('a lost connection reads "Could not reach Finance.", not the browser\'s own words', async () => {
  serve(() => {
    throw new TypeError('Failed to fetch')
  })
  await assert.rejects(load, { message: 'Could not reach Finance.' })
})

test('a refusal keeps the reason the server gave', async () => {
  serve(() => Response.json({ errors: { id: ['This account is archived; restore it first'] } }, { status: 400 }))
  await assert.rejects(load, { message: 'This account is archived; restore it first' })
})
