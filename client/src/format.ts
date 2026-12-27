const dateTimeFormat = new Intl.DateTimeFormat('he-IL', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'Asia/Jerusalem',
})

// השרת מחזיר זמן UTC. המוסך עובד לפי שעון ישראל
export function formatDateTime(utc: string) {
  return dateTimeFormat.format(new Date(utc))
}
