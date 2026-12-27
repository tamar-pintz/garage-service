import { useEffect, useState } from 'react'

const messages = {
  loading: 'בודק חיבור לשרת...',
  ok: 'השרת מחובר',
  error: 'אין חיבור לשרת',
}

export default function ServerStatus() {
  const [status, setStatus] = useState<keyof typeof messages>('loading')

  useEffect(() => {
    const controller = new AbortController()

    async function check() {
      try {
        const response = await fetch('/api/health', { signal: controller.signal })
        const isOk = response.ok && (await response.text()) === 'ok'
        setStatus(isOk ? 'ok' : 'error')
      } catch {
        // הבקשה בוטלה כי הרכיב ירד מהמסך, ולא בגלל תקלה
        if (!controller.signal.aborted) setStatus('error')
      }
    }

    check()
    return () => controller.abort()
  }, [])

  return <p className={`status status-${status}`} role="status">{messages[status]}</p>
}
