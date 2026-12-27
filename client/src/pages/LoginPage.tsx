import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { errorMessage } from '../api'
import { useAuth } from '../auth'
import { getDraft } from '../draft'

export default function LoginPage() {
  const { login, notice } = useAuth()
  const navigate = useNavigate()
  const [userName, setUserName] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState('')
  const [isSending, setIsSending] = useState(false)

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    if (!userName.trim() || !password) {
      setError('יש להזין שם משתמש וסיסמה.')
      return
    }

    setError('')
    setIsSending(true)
    try {
      const user = await login(userName, password)
      // טופס שנקטע כשפג התוקף מחכה במסך הקליטה
      const showDashboard = user.role === 'Manager' && !getDraft(user.id)
      navigate(showDashboard ? '/dashboard' : '/', { replace: true })
    } catch (error) {
      setError(errorMessage(error))
      setIsSending(false)
    }
  }

  return (
    <section className="card login">
      <img className="login-logo" src="/favicon.svg" alt="" />
      <h1>כניסה למערכת</h1>
      {notice && <p className="notice" role="status">{notice}</p>}

      <form onSubmit={handleSubmit} noValidate>
        <label htmlFor="userName">שם משתמש</label>
        <input
          id="userName"
          autoComplete="username"
          autoCapitalize="none"
          spellCheck={false}
          value={userName}
          onChange={(event) => setUserName(event.target.value)}
        />

        <label htmlFor="password">סיסמה</label>
        <input
          id="password"
          type="password"
          dir="ltr"
          autoComplete="current-password"
          value={password}
          onChange={(event) => setPassword(event.target.value)}
        />

        <p className="error" role="alert">{error}</p>
        <button type="submit" className="button" disabled={isSending}>
          {isSending ? 'מתחבר...' : 'כניסה'}
        </button>
      </form>
    </section>
  )
}
