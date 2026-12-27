import { useRef, useState, type FormEvent } from 'react'
import { formatDate, todayInIsrael } from '../format'

// תאריכים בתבנית yyyy-MM-dd, לפי שעון ישראל. בלי תאריכים התקופה היא "הכול"
export type Period = { choice: string; from?: string; to?: string }

export const allTime: Period = { choice: 'all' }

// מספר הימים כולל היום
const presetDays: Record<string, number> = { today: 1, week: 7, month: 30, quarter: 90 }

type Props = { period: Period; onChange: (period: Period) => void }

export default function PeriodPicker({ period, onChange }: Props) {
  const dialog = useRef<HTMLDialogElement>(null)
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [error, setError] = useState('')

  function handleSelect(choice: string) {
    // הבחירה מתחלפת רק באישור החלון, ולכן ביטול משאיר את הקודמת
    if (choice === 'custom') openDialog()
    else if (choice === 'all') onChange(allTime)
    else {
      const today = todayInIsrael()
      onChange({ choice, from: addDays(today, 1 - presetDays[choice]), to: today })
    }
  }

  function openDialog() {
    setFrom(period.from ?? '')
    setTo(period.to ?? '')
    setError('')
    dialog.current?.showModal()
  }

  function handleSubmit(event: FormEvent) {
    event.preventDefault()
    const message = rangeError(from, to)
    setError(message)
    if (message) return
    onChange({ choice: 'custom', from, to })
    dialog.current?.close()
  }

  return (
    <div className="period">
      <label htmlFor="period">תקופה</label>
      <div className="period-row">
        <select id="period" value={period.choice} onChange={(event) => handleSelect(event.target.value)}>
          <option value="all">הכול</option>
          <option value="today">היום</option>
          <option value="week">7 ימים</option>
          <option value="month">30 יום</option>
          <option value="quarter">90 יום</option>
          <option value="custom">טווח מותאם...</option>
        </select>
        {period.from && period.to && (
          <span>
            {period.from === period.to
              ? formatDate(period.from)
              : `מ-${formatDate(period.from)} עד ${formatDate(period.to)}`}
          </span>
        )}
        {/* בחירה חוזרת באותה אפשרות בתיבה לא מפעילה אירוע, ולכן צריך כפתור */}
        {period.choice === 'custom' && (
          <button type="button" className="button secondary" onClick={openDialog}>שינוי תאריכים</button>
        )}
      </div>

      <dialog ref={dialog} className="dialog" aria-labelledby="range-title">
        <form onSubmit={handleSubmit} noValidate>
          <h2 id="range-title">בחירת טווח תאריכים</h2>
          <label htmlFor="range-from">מתאריך</label>
          <input
            id="range-from"
            type="date"
            value={from}
            aria-invalid={Boolean(error)}
            aria-describedby="range-error"
            onChange={(event) => setFrom(event.target.value)}
          />
          <label htmlFor="range-to">עד תאריך (כולל)</label>
          <input
            id="range-to"
            type="date"
            value={to}
            aria-invalid={Boolean(error)}
            aria-describedby="range-error"
            onChange={(event) => setTo(event.target.value)}
          />
          <p id="range-error" className="error" aria-live="polite">{error}</p>
          <div className="dialog-actions">
            <button type="submit" className="button">אישור</button>
            <button type="button" className="button secondary" onClick={() => dialog.current?.close()}>ביטול</button>
          </div>
        </form>
      </dialog>
    </div>
  )
}

// אותם כללים כמו בשרת. בתבנית הזו השוואת טקסט היא גם השוואת תאריכים
function rangeError(from: string, to: string) {
  if (!from || !to) return 'יש לבחור תאריך התחלה ותאריך סיום.'
  if ([from, to].some((date) => date.length !== 10 || date < '2000-01-01' || date > '2100-12-31')) {
    return 'יש לבחור תאריכים בין השנים 2000 ל-2100.'
  }
  if (from > to) return 'תאריך ההתחלה מאוחר מתאריך הסיום.'
  return ''
}

// חישוב ב-UTC, כדי ששעון קיץ לא יזיז את היום
function addDays(date: string, days: number) {
  const result = new Date(`${date}T00:00:00Z`)
  result.setUTCDate(result.getUTCDate() + days)
  return result.toISOString().slice(0, 10)
}
