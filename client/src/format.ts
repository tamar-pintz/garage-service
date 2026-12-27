// השרת מחזיר זמן UTC. המוסך עובד לפי שעון ישראל
const timeZone = 'Asia/Jerusalem'

const dateTimeFormat = new Intl.DateTimeFormat('he-IL', { dateStyle: 'short', timeStyle: 'short', timeZone })
const partsFormat = new Intl.DateTimeFormat('en-US', { year: 'numeric', month: '2-digit', day: '2-digit', timeZone })

export function formatDateTime(utc: string) {
  return dateTimeFormat.format(new Date(utc))
}

// yyyy-MM-dd ל-d.M.yyyy
export function formatDate(date: string) {
  return date.split('-').reverse().map(Number).join('.')
}

// התאריך של היום בתבנית yyyy-MM-dd, גם אם המחשב מכוון לאזור זמן אחר
export function todayInIsrael() {
  const parts = Object.fromEntries(partsFormat.formatToParts(new Date()).map(({ type, value }) => [type, value]))
  return `${parts.year}-${parts.month}-${parts.day}`
}

// yyyy-MM לשם החודש
export function monthName(month: string, style: 'long' | 'short') {
  return new Intl.DateTimeFormat('he-IL', { month: style, timeZone: 'UTC' }).format(new Date(`${month}-01T00:00:00Z`))
}

type NamedVehicle = { manufacturer: string | null; model: string | null; year: number | null }

export function vehicleName({ manufacturer, model, year }: NamedVehicle) {
  return [manufacturer, model, year].filter(Boolean).join(' ') || 'לא ידוע'
}
