import { useEffect, useRef, useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, ApiError, errorMessage } from '../api'
import type { User } from '../auth'
import Icon from '../components/Icon'
import SignatureField from '../components/SignatureField'
import VehicleCard, { type Vehicle } from '../components/VehicleCard'
import { clearDraft, getDraft, keepDraft, type IntakeForm } from '../draft'

type Field = 'plate' | 'fault' | 'treatment' | 'signature'

export default function IntakePage({ user }: { user: User }) {
  const navigate = useNavigate()
  const [draft] = useState(() => getDraft(user.id))
  const [clientRequestId] = useState(() => draft?.clientRequestId ?? crypto.randomUUID())
  const [plate, setPlate] = useState(draft?.plate ?? '')
  const [vehicle, setVehicle] = useState<Vehicle | null>(draft?.vehicle ?? null)
  const [isSearching, setIsSearching] = useState(false)
  const [searchError, setSearchError] = useState('')
  const [fault, setFault] = useState(draft?.fault ?? '')
  const [treatment, setTreatment] = useState(draft?.treatment ?? '')
  const [signature, setSignature] = useState(draft?.signature ?? null)
  const [showErrors, setShowErrors] = useState(false)
  const [isSaving, setIsSaving] = useState(false)
  const [saveError, setSaveError] = useState('')
  // מספר החיפוש האחרון. תשובה של חיפוש קודם שהגיעה באיחור לא מוצגת
  const lastSearch = useRef(0)
  // הערכים העדכניים, גם אם המשתמש המשיך להקליד בזמן ההמתנה לשרת
  const latestForm = useRef<IntakeForm>()
  latestForm.current = { clientRequestId, plate, vehicle, fault, treatment, signature }

  // הטופס כבר הועתק למסך
  useEffect(clearDraft, [])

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

  // כשפג התוקף מוצג מסך הכניסה והטופס יורד מהמסך. הוא יוצג שוב אחרי שאותו משתמש ייכנס
  function keepFormIfExpired(error: unknown) {
    if (error instanceof ApiError && error.status === 401) keepDraft(user.id, latestForm.current!)
  }

  // הפרטים שמוצגים שייכים תמיד למספר שבשדה, כדי שלא יישמר טיפול על רכב אחר
  function resetVehicle() {
    lastSearch.current++
    setVehicle(null)
    setSearchError('')
    setIsSearching(false)
    setSaveError('')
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
      keepFormIfExpired(error)
      if (thisSearch === lastSearch.current) setSearchError(errorMessage(error))
    } finally {
      if (thisSearch === lastSearch.current) setIsSearching(false)
    }
  }

  async function handleSave(event: FormEvent) {
    event.preventDefault()
    if (isSaving) return
    setSaveError('')
    setShowErrors(true)

    const [firstInvalid] = Object.keys(validate())
    if (firstInvalid) {
      document.getElementById(firstInvalid)?.focus()
      return
    }

    setIsSaving(true)
    try {
      const { id } = await api<{ id: string }>('/services', {
        method: 'POST',
        body: {
          clientRequestId,
          // המספר של הרכב שפרטיו מוצגים. את שאר הפרטים השרת לוקח מהמאגר
          plate: vehicle!.plate,
          faultDescription: fault,
          treatmentDescription: treatment,
          signature: signature!.image,
        },
      })
      navigate(`/services/${id}`, { replace: true, state: { justSaved: true } })
    } catch (error) {
      keepFormIfExpired(error)
      setSaveError(`${errorMessage(error)} הפרטים והחתימה נשארו בטופס.`)
      setIsSaving(false)
    }
  }

  return (
    <section className="card narrow intake">
      <h1>קליטת רכב</h1>
      {draft && <p className="notice" role="status">הטופס שוחזר אחרי הכניסה מחדש. הטיפול עוד לא נשמר.</p>}

      <form onSubmit={handleSearch} noValidate>
        <div className="search-row">
          <label htmlFor="plate">מספר רישוי</label>
          {/* נראה כמו לוחית רישוי. הפס הכחול מצויר ב-CSS */}
          <div className="plate" dir="ltr">
            <input
              id="plate"
              inputMode="numeric"
              autoComplete="off"
              value={plate}
              disabled={isSaving}
              onChange={(event) => {
                setPlate(event.target.value)
                resetVehicle()
              }}
              aria-invalid={Boolean(plateError)}
              aria-describedby="plate-error"
            />
          </div>
          <button type="submit" className="button" disabled={isSearching || isSaving}>
            <Icon name="search" />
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
        {/* בזמן השמירה הטופס נעול, כדי ששינוי לא יאבד במעבר למסך הפרטים */}
        <fieldset disabled={isSaving}>
          <div className="two-columns">
            <div>
              <label htmlFor="fault"><Icon name="fault" />תיאור התקלה</label>
              <textarea
                id="fault"
                rows={3}
                value={fault}
                onChange={(event) => setFault(event.target.value)}
                aria-invalid={Boolean(errors.fault)}
                aria-describedby="fault-error"
              />
              <p id="fault-error" className="error" aria-live="polite">{errors.fault}</p>
            </div>

            <div>
              <label htmlFor="treatment"><Icon name="treatment" />אופן הטיפול</label>
              <textarea
                id="treatment"
                rows={3}
                value={treatment}
                onChange={(event) => setTreatment(event.target.value)}
                aria-invalid={Boolean(errors.treatment)}
                aria-describedby="treatment-error"
              />
              <p id="treatment-error" className="error" aria-live="polite">{errors.treatment}</p>
            </div>
          </div>

          <div className="two-columns intake-end">
            <SignatureField initial={draft?.signature} onChange={setSignature} error={errors.signature} />

            <div className="save">
              <p>אחרי השמירה אי אפשר לערוך את הטיפול.</p>
              <button type="submit" className="button">
                <Icon name="save" />
                {isSaving ? 'שומר...' : 'שמירת הטיפול'}
              </button>
            </div>
          </div>
        </fieldset>
        <p className="error" role="alert">{saveError}</p>
      </form>
    </section>
  )
}

function isValidText(text: string) {
  const { length } = text.trim()
  return length >= 3 && length <= 2000
}
