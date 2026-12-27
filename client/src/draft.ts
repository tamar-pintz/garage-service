import type { Signature } from './components/SignatureField'
import type { Vehicle } from './components/VehicleCard'

export type IntakeForm = {
  // מזהה אחד לכל טופס. ניסיון שמירה חוזר לא יוצר טיפול כפול
  clientRequestId: string
  plate: string
  vehicle: Vehicle | null
  fault: string
  treatment: string
  signature: Signature | null
}

// טופס שנקטע כי פג תוקף הכניסה. נשמר בזיכרון הדף בלבד, ולא בדפדפן
let draft: { userId: number; form: IntakeForm } | null = null

export function keepDraft(userId: number, form: IntakeForm) {
  draft = { userId, form }
}

export function clearDraft() {
  draft = null
}

// טופס של משתמש אחר לא מוחזר
export function getDraft(userId: number) {
  return draft?.userId === userId ? draft.form : null
}
