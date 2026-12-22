import { createContext, useContext, useEffect, useState, type ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import { api, onSessionChange, refresh, setSession } from '../api/client'
import type { AuthResponse, Credentials } from '../api/types'

interface Auth {
  user: AuthResponse | null
  isAdmin: boolean
  login: (credentials: Credentials) => Promise<void>
  register: (credentials: Credentials) => Promise<void>
  logout: () => Promise<void>
}

// CONTEXT: shares a value with the whole tree without passing props down level by level.
const AuthContext = createContext<Auth | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<AuthResponse | null>(null)
  const [ready, setReady] = useState(false)

  useEffect(() => { // runs after the first render; [] means "only once"
    onSessionChange(setUser)
    refresh().finally(() => setReady(true))
  }, [])

  const login = async (body: Credentials) =>
    setSession(await api<AuthResponse>('/api/auth/login', { method: 'POST', body }))

  const value: Auth = {
    user,
    isAdmin: user?.roles.includes('Admin') ?? false,
    login,
    register: async (body) => { await api('/api/auth/register', { method: 'POST', body }); await login(body) },
    logout: async () => { await api('/api/auth/logout', { method: 'POST' }).finally(() => setSession(null)) },
  }

  if (!ready) return <p>Loading...</p>
  return <AuthContext value={value}>{children}</AuthContext>
}

// CUSTOM HOOK
export function useAuth() {
  const auth = useContext(AuthContext)
  if (!auth) throw new Error('useAuth must be used inside AuthProvider')
  return auth
}

// PROTECTED ROUTE: the React version of an Angular guard.
export function ProtectedRoute({ children }: { children: ReactNode }) {
  const { user } = useAuth()
  const location = useLocation()
  return user ? children : <Navigate to="/login" replace state={{ from: location.pathname }} />
}
