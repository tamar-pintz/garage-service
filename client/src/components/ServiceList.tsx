import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, errorMessage } from '../api'
import { formatDateTime, vehicleName } from '../format'

type ServiceSummary = {
  id: string
  plate: string
  manufacturer: string | null
  model: string | null
  year: number | null
  faultDescription: string
  treatmentDescription: string
  createdAtUtc: string
  createdBy: string
}

// טבלה במחשב, רשימה של שתי שורות לטיפול בטלפון. המעבר נעשה ב-CSS בלבד
// בלי תאריכים מוצגים כל הטיפולים
export default function ServiceList({ from = '', to = '' }: { from?: string; to?: string }) {
  const [search, setSearch] = useState('')
  const [services, setServices] = useState<ServiceSummary[] | null>(null)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)
  const query = search.trim()

  // בהחלפת תקופה לא משאירים על המסך טיפולים של התקופה הקודמת
  useEffect(() => {
    setServices(null)
    setError('')
  }, [from, to])

  useEffect(() => {
    // תשובה של חיפוש קודם שהגיעה באיחור לא מוצגת
    let isCurrent = true

    async function load() {
      try {
        const found = await api<ServiceSummary[]>(`/services?${new URLSearchParams({ search: query, from, to })}`)
        if (!isCurrent) return
        setServices(found)
        setError('')
      } catch (error) {
        if (!isCurrent) return
        setServices(null)
        setError(errorMessage(error))
      }
    }

    // המתנה קצרה, כדי לא לפנות לשרת בכל הקשה
    const timer = setTimeout(load, query ? 300 : 0)
    return () => {
      isCurrent = false
      clearTimeout(timer)
    }
  }, [query, from, to, attempt])

  return (
    <>
      <label htmlFor="service-search">חיפוש לפי מספר רישוי, דגם או טקסט</label>
      <input
        id="service-search"
        className="list-search"
        type="search"
        autoComplete="off"
        maxLength={100}
        value={search}
        onChange={(event) => setSearch(event.target.value)}
      />

      <p className="list-status" role="status">{statusText()}</p>
      {error && (
        <>
          <p className="error" role="alert">{error}</p>
          <button type="button" className="button" onClick={() => { setError(''); setAttempt(attempt + 1) }}>
            ניסיון נוסף
          </button>
        </>
      )}

      {services && services.length > 0 && (
        <table className="services">
          <thead>
            <tr>
              <th>תאריך</th>
              <th>מספר רישוי</th>
              <th>רכב</th>
              <th>תקלה</th>
              <th>טיפול</th>
              <th>נרשם על ידי</th>
              <th><span className="visually-hidden">פרטים</span></th>
            </tr>
          </thead>
          <tbody>
            {services.map((service) => (
              <tr key={service.id}>
                <td className="service-date">{formatDateTime(service.createdAtUtc)}</td>
                <td className="service-plate">{service.plate}</td>
                <td className="service-vehicle"><bdi>{vehicleName(service)}</bdi></td>
                <td className="service-fault"><div className="clamp" dir="auto">{service.faultDescription}</div></td>
                <td className="wide-only"><div className="clamp" dir="auto">{service.treatmentDescription}</div></td>
                <td className="wide-only service-author">{service.createdBy}</td>
                <td className="service-link">
                  <Link to={`/services/${service.id}`} aria-label={`פרטי הטיפול ברכב ${service.plate}`}>פרטים</Link>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </>
  )

  function statusText() {
    if (error) return ''
    if (!services) return 'טוען טיפולים...'
    if (services.length > 0) return `טיפולים ברשימה: ${services.length}`
    if (query) return 'לא נמצאו טיפולים שמתאימים לחיפוש.'
    return from || to ? 'לא נרשמו טיפולים בתקופה שנבחרה.' : 'עוד לא נרשמו טיפולים.'
  }
}
