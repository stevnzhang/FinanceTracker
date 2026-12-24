import createClient from 'openapi-fetch'
import type { paths } from '../api/schema'

/** Typed client generated from the API schema (npm run api); same origin in development and production */
export const api = createClient<paths>({ baseUrl: '' })

/** Names this open page, so the server doesn't tell it about its own saves */
export const PAGE_ID = Math.random().toString(36).slice(2)

// A lost connection would otherwise show the browser's own words, such as "Failed to fetch"
api.use({
  onRequest: ({ request }) => request.headers.set('X-Page', PAGE_ID),
  onError: () => new Error('Could not reach Finance.'),
})
