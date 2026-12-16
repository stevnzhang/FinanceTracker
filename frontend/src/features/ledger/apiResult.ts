// Turns an API answer into its data, or an error the form can show

/** A rule the server refused, with the field it names, such as "name" */
export class RefusedError extends Error {
  readonly errors: Record<string, string[]>

  constructor(errors: Record<string, string[]>) {
    super(Object.values(errors).flat()[0] ?? 'Could not save.')
    this.errors = errors
  }
}

/** The answer's data; empty is for answers with no body, such as a delete */
export function checked<T>(result: { data?: T; error?: unknown; response: Response }, empty = false): T {
  if (result.response.ok && (empty || result.data !== undefined)) return result.data as T
  const errors = (result.error as { errors?: Record<string, string[]> } | undefined)?.errors
  throw errors ? new RefusedError(errors) : new Error('Could not reach Finance.')
}
