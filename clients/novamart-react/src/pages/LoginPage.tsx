import { useActionState } from 'react'
import { useLocation, useNavigate } from 'react-router'
import { useAuth } from '../auth/AuthContext'

export function LoginPage() {
  const { login, register } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()

  // REACT 19 ACTION: the form calls this function; "pending" and the error come for free.
  const [error, submit, pending] = useActionState(async (_old: string, form: FormData) => {
    const credentials = { email: String(form.get('email')), password: String(form.get('password')) }
    try {
      await (form.get('intent') === 'register' ? register(credentials) : login(credentials))
      navigate((location.state as { from?: string } | null)?.from ?? '/')
      return ''
    } catch (e) {
      return (e as Error).message
    }
  }, '')

  return (
    <>
      <h2>Sign in</h2>
      <form className="card" action={submit}>
        <input name="email" type="email" placeholder="Email" required />
        <input name="password" type="password" placeholder="Password (8+ characters)" minLength={8} required />
        <button name="intent" value="login" disabled={pending}>Login</button>
        <button name="intent" value="register" disabled={pending}>Register</button>
        {error && <p className="error">{error}</p>}
      </form>
    </>
  )
}
