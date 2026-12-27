import { useEffect, useState } from 'react'
import { Link, useLocation, useParams } from 'react-router-dom'
import { api, errorMessage } from '../api'
import VehicleCard, { type Vehicle } from '../components/VehicleCard'
import { formatDateTime } from '../format'

type ServiceDetails = {
  id: string
  vehicle: Vehicle
  faultDescription: string
  treatmentDescription: string
  createdAtUtc: string
  createdBy: string
}

export default function ServiceDetailsPage() {
  const { id } = useParams()
  // מסך הקליטה מעביר לכאן אחרי שמירה
  const justSaved = useLocation().state?.justSaved === true
  const [service, setService] = useState<ServiceDetails | null>(null)
  const [error, setError] = useState('')
  const [signatureFailed, setSignatureFailed] = useState(false)
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    let isCurrent = true
    setService(null)
    setError('')
    setSignatureFailed(false)
    api<ServiceDetails>(`/services/${encodeURIComponent(id!)}`)
      .then((found) => isCurrent && setService(found))
      .catch((error) => isCurrent && setError(errorMessage(error)))
    return () => { isCurrent = false }
  }, [id, attempt])

  return (
    <section className="card narrow">
      <h1>פרטי טיפול</h1>
      {justSaved && <p className="notice success" role="status">הטיפול והחתימה נשמרו בהצלחה.</p>}

      {error && (
        <>
          <p className="error" role="alert">{error}</p>
          <button type="button" className="button" onClick={() => setAttempt(attempt + 1)}>ניסיון נוסף</button>
        </>
      )}
      {!service && !error && <p role="status">טוען...</p>}

      {service && (
        <>
          <p>נרשם ב-{formatDateTime(service.createdAtUtc)} על ידי {service.createdBy}</p>
          <VehicleCard vehicle={service.vehicle} />
          <div className="two-columns">
            <div>
              <h2>תיאור התקלה</h2>
              <p className="free-text" dir="auto">{service.faultDescription}</p>
            </div>
            <div>
              <h2>אופן הטיפול</h2>
              <p className="free-text" dir="auto">{service.treatmentDescription}</p>
            </div>
          </div>
          <h2>חתימה</h2>
          {signatureFailed
            ? <p className="error" role="alert">לא ניתן לטעון את החתימה. אפשר לרענן את הדף ולנסות שוב.</p>
            : (
              <img
                className="signature-image"
                src={`/api/services/${service.id}/signature`}
                alt={`החתימה של ${service.createdBy}`}
                onError={() => setSignatureFailed(true)}
              />
            )}
        </>
      )}

      <p className="page-links">
        <Link to="/services">לכל הטיפולים</Link>
        <Link to="/">קליטת רכב נוסף</Link>
      </p>
    </section>
  )
}
