import { useRef, useState, type FormEvent } from 'react'
import { api, errorMessage } from '../api'
import SignatureField from '../components/SignatureField'
import VehicleCard, { type Vehicle } from '../components/VehicleCard'

type Field = 'plate' | 'fault' | 'treatment' | 'signature'

export default function IntakePage() {
  const [plate, setPlate] = useState('')
  const [vehicle, setVehicle] = useState<Vehicle | null>(null)
  const [isSearching, setIsSearching] = useState(false)
  const [searchError, setSearchError] = useState('')
  const [fault, setFault] = useState('')
  const [treatment, setTreatment] = useState('')
  const [signature, setSignature] = useState('')
  const [showErrors, setShowErrors] = useState(false)
  const [notice, setNotice] = useState('')
  // מספר החיפוש האחרון. תשובה של חיפוש קודם שהגיעה באיחור לא מוצגת
  const lastSearch = useRef(0)

  // השגיאות מחושבות בכל הקלדה, ולכן נעלמות ברגע שהשדה תקין
  const errors: Partial<Record<Field, string>> = showErrors ? validate() : {}
  const plateError = searchError || errors.plate

  function validate() {
    const result: Partial<Record<Field, string>> = {}
    if (!vehicle) result.plate = 'יש לחפש רכב ולוודא שפרטיו מוצגים.'
    if (!isValidText(fault)) result.fault = 'יש לתאר את התקלה, ב-3 עד 2,000 תווים.'
    if (!isValidText(treatment)) result.treatment = 'יש לתאר את הטיפול, ב-3 עד 2,000 תווים.'
    if (!signature) result.signature = 'יש לחתום בתוך המסגרת.'
    return result
  }

  // הפרטים שמוצגים שייכים תמיד למספר שבשדה, כדי שלא יישמר טיפול על רכב אחר
  function resetVehicle() {
    lastSearch.current++
    setVehicle(null)
    setSearchError('')
    setIsSearching(false)
    setNotice('')
  }

  async function handleSearch(event: FormEvent) {
    event.preventDefault()
    resetVehicle()

    // השרת בודק שוב. כאן הבדיקה חוסכת פנייה מיותרת
    if (!/^[0-9]{7,8}$/.test(plate.replace(/[-\s]/g, ''))) {
      setSearchError('מספר רישוי צריך להכיל 7 או 8 ספרות.')
      return
    }

    const thisSearch = lastSearch.current
    setIsSearching(true)
    try {
      const found = await api<Vehicle>(`/vehicles/${encodeURIComponent(plate)}`)
      if (thisSearch === lastSearch.current) setVehicle(found)
    } catch (error) {
      if (thisSearch === lastSearch.current) setSearchError(errorMessage(error))
    } finally {
      if (thisSearch === lastSearch.current) setIsSearching(false)
    }
  }

  function handleSave(event: FormEvent) {
    event.preventDefault()
    setNotice('')
    setShowErrors(true)

    const [firstInvalid] = Object.keys(validate())
    if (firstInvalid) {
      document.getElementById(firstInvalid)?.focus()
      return
    }
    setNotice('הטופס מלא ותקין, אבל עוד לא נשמר: השמירה עדיין לא פעילה.')
  }

  return (
    <section className="card">
      <h1>קליטת רכב</h1>

      <form onSubmit={handleSearch} noValidate>
        <label htmlFor="plate">מספר רישוי</label>
        <div className="search-row">
          <input
            id="plate"
            dir="ltr"
            inputMode="numeric"
            autoComplete="off"
            value={plate}
            onChange={(event) => {
              setPlate(event.target.value)
              resetVehicle()
            }}
            aria-invalid={Boolean(plateError)}
            aria-describedby="plate-error"
          />
          <button type="submit" className="button" disabled={isSearching}>
            {isSearching ? 'מחפש...' : 'חיפוש'}
          </button>
        </div>
        <p id="plate-error" className="error" aria-live="polite">{plateError}</p>
      </form>

      <div aria-live="polite">
        {isSearching && <p>מחפש במאגר משרד התחבורה...</p>}
        {vehicle && <VehicleCard vehicle={vehicle} />}
      </div>

      <form onSubmit={handleSave} noValidate>
        <label htmlFor="fault">תיאור התקלה</label>
        <textarea
          id="fault"
          rows={3}
          value={fault}
          onChange={(event) => setFault(event.target.value)}
          aria-invalid={Boolean(errors.fault)}
          aria-describedby="fault-error"
        />
        <p id="fault-error" className="error" aria-live="polite">{errors.fault}</p>

        <label htmlFor="treatment">אופן הטיפול</label>
        <textarea
          id="treatment"
          rows={3}
          value={treatment}
          onChange={(event) => setTreatment(event.target.value)}
          aria-invalid={Boolean(errors.treatment)}
          aria-describedby="treatment-error"
        />
        <p id="treatment-error" className="error" aria-live="polite">{errors.treatment}</p>

        <SignatureField onChange={setSignature} error={errors.signature} />

        <button type="submit" className="button">שמירת הטיפול</button>
        <div aria-live="polite">{notice && <p className="notice">{notice}</p>}</div>
      </form>
    </section>
  )
}

function isValidText(text: string) {
  const { length } = text.trim()
  return length >= 3 && length <= 2000
}
