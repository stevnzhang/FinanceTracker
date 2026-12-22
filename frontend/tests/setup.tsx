import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { renderToString } from 'react-dom/server'
import { ToastContext, type Toast } from '../src/design/useToast'

type Sent = { method: string; path: string; query: URLSearchParams; body: unknown }
type Answer = (sent: Sent) => unknown

let answer: Answer = () => ({})
export const sent: Sent[] = []

/** Answers every call to the server from here on; throw to act like a lost connection, return undefined for an empty answer */
export function serve(next: Answer) {
  answer = next
  sent.length = 0
}

/** An answer that arrives when the test says so */
export function later<T>() {
  let arrive!: (value: T) => void
  const promise = new Promise<T>((resolve) => (arrive = resolve))
  return { promise, arrive }
}

/** Lets everything that can already run, run */
export const settle = () => new Promise((resolve) => setTimeout(resolve, 20))

// The API client keeps the Request and fetch it finds when it loads, and Node needs a full address
const NodeRequest = globalThis.Request
globalThis.Request = class extends NodeRequest {
  constructor(input: RequestInfo | URL, init?: RequestInit) {
    super(typeof input === 'string' ? new URL(input, 'http://finance.test') : input, init)
  }
}
globalThis.fetch = async (input) => {
  const request = input as Request
  const url = new URL(request.url)
  const text = await request.text()
  const call = { method: request.method, path: url.pathname, query: url.searchParams, body: text ? JSON.parse(text) : undefined }
  sent.push(call)
  const body = await answer(call)
  if (body instanceof Response) return body
  return body === undefined ? new Response(null, { status: 204 }) : Response.json(body)
}

/** Runs a hook once, as a page would, and returns what it gave with the query cache and the toasts it shows */
export function runHook<T>(hook: () => T) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  const toasts: Toast[] = []
  const show = (message: string, undo: Toast['undo']) => void toasts.push({ message, undo })
  let result!: T
  function Page() {
    result = hook()
    return null
  }
  renderToString(
    <QueryClientProvider client={queryClient}>
      <ToastContext.Provider value={{ toast: null, show, dismiss: () => {}, hosts: [], setHosts: () => {} }}>
        <Page />
      </ToastContext.Provider>
    </QueryClientProvider>,
  )
  return { result, queryClient, toasts }
}
