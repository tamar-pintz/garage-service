import { useState } from 'react'
import { NavLink, Route, Routes } from 'react-router-dom'
import { errorMessage } from './api'
import { useAuth } from './auth'
import DashboardPage from './pages/DashboardPage'
import IntakePage from './pages/IntakePage'
import LoginPage from './pages/LoginPage'
import NotFoundPage from './pages/NotFoundPage'
import ServiceDetailsPage from './pages/ServiceDetailsPage'
import ServicesPage from './pages/ServicesPage'

export default function App() {
  const { user, loadError, reload, logout } = useAuth()
  const [logoutError, setLogoutError] = useState('')
  const isManager = user?.role === 'Manager'

  async function handleLogout() {
    setLogoutError('')
    try {
      await logout()
    } catch (error) {
      setLogoutError(errorMessage(error))
    }
  }

  function renderPage() {
    if (loadError) {
      return (
        <section className="card">
          <p className="error" role="alert">{loadError}</p>
          <button type="button" className="button" onClick={reload}>ניסיון נוסף</button>
        </section>
      )
    }
    if (user === undefined) return <p role="status">טוען...</p>
    if (user === null) return <LoginPage />

    return (
      <Routes>
        <Route path="/" element={<IntakePage user={user} />} />
        <Route path="/services" element={<ServicesPage />} />
        <Route path="/services/:id" element={<ServiceDetailsPage />} />
        {/* נוחות בלבד. ההרשאה עצמה נאכפת בשרת */}
        <Route path="/dashboard" element={isManager ? <DashboardPage /> : <ManagerOnlyMessage />} />
        <Route path="*" element={<NotFoundPage />} />
      </Routes>
    )
  }

  return (
    <>
      <header className="header">
        <div className="brand">
          <img src="/favicon.svg" alt="" />
          <span>ניהול טיפולי רכב</span>
        </div>
        {user && (
          <>
            <nav className="nav" aria-label="תפריט ראשי">
              <NavLink to="/" end>קליטת רכב</NavLink>
              <NavLink to="/services">טיפולים</NavLink>
              {isManager && <NavLink to="/dashboard">דשבורד</NavLink>}
            </nav>
            <div className="user">
              <span>{user.displayName}</span>
              <button type="button" onClick={handleLogout}>יציאה</button>
            </div>
          </>
        )}
      </header>

      <main className="main">
        {user && logoutError && <p className="error" role="alert">{logoutError}</p>}
        {renderPage()}
      </main>
    </>
  )
}

function ManagerOnlyMessage() {
  return (
    <section className="card">
      <h1>אין הרשאה</h1>
      <p>הדשבורד פתוח למנהל המוסך בלבד.</p>
    </section>
  )
}
