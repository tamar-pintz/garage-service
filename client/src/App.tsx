import { NavLink, Route, Routes } from 'react-router-dom'
import ServerStatus from './ServerStatus'
import DashboardPage from './pages/DashboardPage'
import IntakePage from './pages/IntakePage'
import NotFoundPage from './pages/NotFoundPage'
import ServicesPage from './pages/ServicesPage'

export default function App() {
  return (
    <>
      <header className="header">
        <span className="brand">ניהול טיפולי רכב</span>
        <nav className="nav" aria-label="תפריט ראשי">
          <NavLink to="/" end>קליטת רכב</NavLink>
          <NavLink to="/services">טיפולים</NavLink>
          <NavLink to="/dashboard">דשבורד</NavLink>
        </nav>
      </header>

      <main className="main">
        <Routes>
          <Route path="/" element={<IntakePage />} />
          <Route path="/services" element={<ServicesPage />} />
          <Route path="/dashboard" element={<DashboardPage />} />
          <Route path="*" element={<NotFoundPage />} />
        </Routes>
      </main>

      <footer className="footer">
        <ServerStatus />
      </footer>
    </>
  )
}
