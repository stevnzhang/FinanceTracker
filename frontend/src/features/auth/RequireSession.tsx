import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import { LoadError } from '../../design/LoadError'
import { useSession } from './useSession'

/** Shows its children when signed in, otherwise goes to sign-in and comes back after */
export function RequireSession({ children }: { children: ReactNode }) {
  const session = useSession()
  const location = useLocation()

  if (session.isPending) return null // a blank page for a moment; no spinner
  if (session.isError)
    return (
      <LoadError className="p-6" message="Finance isn't reachable right now." busy={session.isFetching} onRetry={() => void session.refetch()} />
    )
  if (!session.data.signedIn) return <Navigate to="/login" replace state={{ from: location.pathname }} />
  return children
}
