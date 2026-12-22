import assert from 'node:assert/strict'
import { test } from 'node:test'
import { inAccount, sharedName } from '../src/features/import/columnDraft'
import type { FileMapping, PreviewFile } from '../src/features/import/useImport'

const columns = { roles: ['Date', 'Description', 'Amount'], purchasesPositive: true, dateLayout: 'M/d/yyyy' } as const
const file = { fileName: 'chase.csv', accountId: 'visa', columns: { mapping: columns } } as unknown as PreviewFile
const other = { fileName: 'other.csv', accountId: 'checking' } as FileMapping

test('a file sent to another account keeps its columns and is remembered for that account', () => {
  assert.deepEqual(inAccount(file, 'mastercard', [other]), [other, { fileName: 'chase.csv', accountId: 'mastercard', saveFormat: true, ...columns }])
})

test('a file whose columns were not to be remembered stays that way when its account changes', () => {
  const [chosen] = inAccount(file, 'visa', [])
  const [moved] = inAccount(file, 'mastercard', [{ ...chosen, saveFormat: false }])
  assert.equal(moved.accountId, 'mastercard')
  assert.equal(moved.saveFormat, false)
})

test('two files with the same name are found whatever their capitals', () => {
  assert.equal(sharedName([{ name: 'activity.csv' }, { name: 'visa.csv' }, { name: 'Activity.CSV' }]), 'Activity.CSV')
  assert.equal(sharedName([{ name: 'activity.csv' }, { name: 'visa.csv' }]), undefined)
})
