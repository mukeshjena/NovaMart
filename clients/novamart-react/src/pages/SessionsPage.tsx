import { useEffect, useState } from 'react'
import { api } from '../api/client'
import type { Session } from '../api/types'

export function SessionsPage() {
  const [sessions, setSessions] = useState<Session[] | null>(null)

  const load = () => api<Session[]>('/api/auth/sessions').then(setSessions)
  useEffect(() => { void load() }, [])

  const end = async (id: string) => { await api(`/api/auth/sessions/${id}`, { method: 'DELETE' }); await load() }

  if (!sessions) return <p>Loading...</p> // CONDITIONAL RENDERING
  return (
    <>
      <h2>Where you are signed in</h2>
      <table>
        <tbody>
          {sessions.map((s) => (
            <tr key={s.sessionId}>
              <td>{s.device}</td>
              <td>{s.ipAddress}</td>
              <td>{new Date(s.signedInUtc).toLocaleString()}</td>
              <td>{s.current ? 'This device' : <button onClick={() => end(s.sessionId)}>Log out</button>}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </>
  )
}
