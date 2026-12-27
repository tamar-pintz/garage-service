export class ApiError extends Error {
  constructor(readonly status: number, message: string) {
    super(message)
  }
}

type Options = {
  method?: 'GET' | 'POST'
  body?: unknown
  // בכניסה ובבדיקה הראשונה 401 הוא תשובה רגילה, ולא סימן שפג התוקף
  allow401?: boolean
}

let onSessionExpired = () => {}

export function setSessionExpiredHandler(handler: () => void) {
  onSessionExpired = handler
}

// כל הפניות לשרת עוברות כאן. בכישלון נזרקת ApiError עם הודעה שאפשר להציג למשתמש
export async function api<T = void>(path: string, { method = 'GET', body, allow401 }: Options = {}): Promise<T> {
  const headers: Record<string, string> = { 'X-Garage-Client': 'web' }
  if (body !== undefined) headers['Content-Type'] = 'application/json'

  let response: Response
  try {
    response = await fetch(`/api${path}`, { method, headers, body: JSON.stringify(body) })
  } catch {
    throw new ApiError(0, 'אין חיבור לשרת. יש לבדוק את החיבור ולנסות שוב.')
  }

  // תשובה בלי JSON, למשל 204, היא תקינה
  const data = await response.json().catch(() => null)
  if (response.ok) return data as T

  if (response.status === 401 && !allow401) onSessionExpired()
  throw new ApiError(response.status, data?.message ?? 'הפעולה נכשלה. אפשר לנסות שוב בעוד רגע.')
}

export function errorMessage(error: unknown) {
  return error instanceof ApiError ? error.message : 'אירעה תקלה. אפשר לנסות שוב.'
}
