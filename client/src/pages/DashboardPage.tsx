import { useEffect, useState } from 'react'
import { api, errorMessage } from '../api'
import MonthlyChart, { type MonthCount } from '../components/MonthlyChart'
import PeriodPicker, { allTime, type Period } from '../components/PeriodPicker'
import ServiceList from '../components/ServiceList'
import { vehicleName } from '../format'

type RepeatVehicle = {
  plate: string
  manufacturer: string | null
  model: string | null
  year: number | null
  serviceCount: number
}

type Summary = {
  serviceCount: number
  vehicleCount: number
  repeatVehicles: RepeatVehicle[]
  months: MonthCount[]
}

export default function DashboardPage() {
  const [period, setPeriod] = useState<Period>(allTime)
  const [summary, setSummary] = useState<Summary | null>(null)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)
  const [showRepeats, setShowRepeats] = useState(false)
  const { from = '', to = '' } = period

  useEffect(() => {
    // תשובה של תקופה קודמת שהגיעה באיחור לא מוצגת
    let isCurrent = true
    setSummary(null)
    setError('')
    api<Summary>(`/dashboard?${new URLSearchParams({ from, to })}`)
      .then((found) => isCurrent && setSummary(found))
      .catch((error) => isCurrent && setError(errorMessage(error)))
    return () => { isCurrent = false }
  }, [from, to, attempt])

  const repeats = summary?.repeatVehicles ?? []

  return (
    <section className="card">
      <h1>דשבורד</h1>
      <PeriodPicker period={period} onChange={setPeriod} />

      {error ? (
        <>
          <p className="error" role="alert">{error}</p>
          <button type="button" className="button" onClick={() => setAttempt(attempt + 1)}>ניסיון נוסף</button>
        </>
      ) : (
        <div className="stats" aria-live="polite" aria-busy={!summary}>
          <div className="stat">
            <span>טיפולים</span>
            <strong>{summary?.serviceCount ?? '–'}</strong>
          </div>
          <div className="stat">
            <span>רכבים שונים</span>
            <strong>{summary?.vehicleCount ?? '–'}</strong>
          </div>
          <button
            type="button"
            className="stat"
            aria-expanded={showRepeats && repeats.length > 0}
            disabled={repeats.length === 0}
            onClick={() => setShowRepeats(!showRepeats)}
          >
            <span>רכבים עם יותר מטיפול אחד</span>
            <strong>{summary ? repeats.length : '–'}</strong>
            {repeats.length > 0 && <span className="stat-action">{showRepeats ? 'הסתרה' : 'הצגת הרכבים'}</span>}
          </button>
        </div>
      )}

      {showRepeats && repeats.length > 0 && (
        <ul className="repeats" aria-label="רכבים עם יותר מטיפול אחד בתקופה">
          {repeats.map((vehicle) => (
            <li key={vehicle.plate}>
              <strong>{vehicle.plate}</strong>
              <bdi>{vehicleName(vehicle)}</bdi>
              <span className="repeat-count">{vehicle.serviceCount} טיפולים</span>
            </li>
          ))}
        </ul>
      )}

      {!error && summary?.serviceCount !== 0 && (
        <MonthlyChart months={summary?.months ?? []} isPartial={Boolean(from || to)} />
      )}

      <h2>רשימת הטיפולים</h2>
      <ServiceList from={from} to={to} />
    </section>
  )
}
