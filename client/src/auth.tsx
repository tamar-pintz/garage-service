import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react'
import { api, ApiError, errorMessage, setSessionExpiredHandler } from './api'

export type User = { id: number; displayName: string; role: 'Manager' | 'Mechanic' }

type Auth = {
  // undefined: עוד לא ידוע. null: אין משתמש מחובר
  user: User | null | undefined
  loadError: string
  notice: string
  reload: () => void
  login: (userName: string, password: string) => Promise<User>
  logout: () => Promise<void>
}

const AuthContext = createContext<Auth | null>(null)

export function useAuth() {
  const auth = useContext(AuthContext)
  if (!auth) throw new Error('useAuth must be used inside AuthProvider')
  return auth
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>()
  const [loadError, setLoadError] = useState('')
  const [notice, setNotice] = useState('')

  // העוגייה חסומה ל-JavaScript, ולכן שואלים את השרת מי מחובר
  const reload = useCallback(async () => {
    setLoadError('')
    try {
      setUser(await api<User>('/auth/me', { allow401: true }))
    } catch (error) {
      if (error instanceof ApiError && error.status === 401) setUser(null)
      else setLoadError(errorMessage(error))
    }
  }, [])

  useEffect(() => {
    setSessionExpiredHandler(() => {
      setUser(null)
      setNotice('פג תוקף הכניסה, יש להתחבר שוב')
    })
    reload()
  }, [reload])

  async function login(userName: string, password: string) {
    const loggedIn = await api<User>('/auth/login', { method: 'POST', body: { userName, password }, allow401: true })
    setNotice('')
    setUser(loggedIn)
    return loggedIn
  }

  async function logout() {
    await api('/auth/logout', { method: 'POST' })
    setUser(null)
  }

  return (
    <AuthContext.Provider value={{ user, loadError, notice, reload, login, logout }}>
      {children}
    </AuthContext.Provider>
  )
}
