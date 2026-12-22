import type { AuthResponse } from './types'

// The access token is kept in a module variable (memory), not in localStorage.
let accessToken: string | null = null
let refreshing: Promise<AuthResponse | null> | null = null
let listener: (session: AuthResponse | null) => void = () => {}

export const getToken = () => accessToken
export const onSessionChange = (callback: typeof listener) => { listener = callback }

export function setSession(session: AuthResponse | null) {
  accessToken = session?.accessToken ?? null
  listener(session)
}

export class ApiError extends Error {
  status: number
  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

// SINGLE FLIGHT: everyone waiting for a new token shares one PROMISE.
export function refresh(): Promise<AuthResponse | null> {
  refreshing ??= fetch('/api/auth/refresh', { method: 'POST' })
    .then(async (response) => {
      const session = response.ok ? ((await response.json()) as AuthResponse) : null
      setSession(session)
      return session
    })
    .finally(() => { refreshing = null })
  return refreshing
}

interface Options {
  method?: 'GET' | 'QUERY' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'
  body?: unknown
  headers?: Record<string, string>
  signal?: AbortSignal
}

// GENERIC fetch wrapper: the one place for headers, errors and token refresh.
export async function api<T>(url: string, options: Options = {}, retried = false): Promise<T> {
  const response = await fetch(url, {
    method: options.method ?? 'GET',
    signal: options.signal,
    headers: {
      ...(options.body ? { 'Content-Type': 'application/json' } : {}),
      ...(accessToken ? { Authorization: `Bearer ${accessToken}` } : {}),
      ...options.headers,
    },
    body: options.body ? JSON.stringify(options.body) : undefined,
  })

  const isLogin = /\/api\/auth\/(login|register)/.test(url)
  if (response.status === 401 && !retried && !isLogin && (await refresh())) return api<T>(url, options, true)

  if (!response.ok) { // fetch does NOT throw on 4xx or 5xx, so check it yourself
    const problem = await response.json().catch(() => null)
    throw new ApiError(response.status, problem?.detail ?? problem?.title ?? response.statusText)
  }
  const text = await response.text()
  return (text ? JSON.parse(text) : undefined) as T
}
