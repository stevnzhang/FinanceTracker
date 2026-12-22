// Runs every tests/*.test.ts and .tsx with Node's own test runner, loading the app's code through Vite
import { globSync } from 'node:fs'
import { createServer } from 'vite'

const server = await createServer({ server: { middlewareMode: true, ws: false }, appType: 'custom', optimizeDeps: { noDiscovery: true }, logLevel: 'error' })
await server.ssrLoadModule('/tests/setup.tsx')
for (const file of globSync('tests/*.test.{ts,tsx}')) await server.ssrLoadModule('/' + file.replaceAll('\\', '/'))
await server.close()
