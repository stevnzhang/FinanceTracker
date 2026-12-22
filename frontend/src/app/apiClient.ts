import createClient from 'openapi-fetch'
import type { paths } from '../api/schema'

/** Typed client generated from the API schema (npm run api); same origin in development and production */
export const api = createClient<paths>({ baseUrl: '' })

// A lost connection would otherwise show the browser's own words, such as "Failed to fetch"
api.use({ onError: () => new Error('Could not reach Finance.') })
