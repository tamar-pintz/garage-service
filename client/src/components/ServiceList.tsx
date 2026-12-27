import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, errorMessage } from '../api'
import { formatDateTime } from '../format'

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

// טבלה במחשב, כרטיסים בטלפון. המעבר נעשה ב-CSS בלבד
export default function ServiceList() {
  const [search, setSearch] = useState('')
  const [services, setServices] = useState<ServiceSummary[] | null>(null)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)
  const query = search.trim()

  useEffect(() => {
    // תשובה של חיפוש קודם שהגיעה באיחור לא מוצגת
    let isCurrent = true

    async function load() {
      try {
        const found = await api<ServiceSummary[]>(`/services?search=${encodeURIComponent(query)}`)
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
  }, [query, attempt])

  return (
    <>
      <label htmlFor="service-search">חיפוש לפי מספר רישוי, דגם או טקסט</label>
      <input
        id="service-search"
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
                <td data-label="תאריך">{formatDateTime(service.createdAtUtc)}</td>
                <td data-label="מספר רישוי">{service.plate}</td>
                <td data-label="רכב"><bdi>{vehicleName(service)}</bdi></td>
                <td data-label="תקלה"><div className="clamp" dir="auto">{service.faultDescription}</div></td>
                <td data-label="טיפול"><div className="clamp" dir="auto">{service.treatmentDescription}</div></td>
                <td data-label="נרשם על ידי">{service.createdBy}</td>
                <td>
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
    return query ? 'לא נמצאו טיפולים שמתאימים לחיפוש.' : 'עוד לא נרשמו טיפולים.'
  }
}

function vehicleName({ manufacturer, model, year }: ServiceSummary) {
  return [manufacturer, model, year].filter(Boolean).join(' ') || 'לא ידוע'
}
