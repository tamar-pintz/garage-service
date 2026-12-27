import { useEffect, useRef } from 'react'
import SignaturePad from 'signature_pad'

type Props = {
  // תמונת PNG כ-data URL, או מחרוזת ריקה כשאין חתימה
  onChange: (signature: string) => void
  error?: string
}

export default function SignatureField({ onChange, error }: Props) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  const padRef = useRef<SignaturePad>()

  useEffect(() => {
    const canvas = canvasRef.current!
    const pad = new SignaturePad(canvas, { penColor: '#14213d' })
    padRef.current = pad
    let lastWidth = 0
    let lastRatio = 0

    // שינוי מידות מוחק את הקנבס. לכן שומרים את הנקודות, מתאימים אותן לרוחב החדש ומציירים שוב
    function resize() {
      const width = canvas.clientWidth
      const ratio = window.devicePixelRatio
      if (!width || (width === lastWidth && ratio === lastRatio)) return

      // יחס הגובה לרוחב קבוע ב-CSS, ולכן מכפיל אחד מתאים לשני הצירים
      const scale = lastWidth ? width / lastWidth : 1
      const strokes = pad.toData().map((stroke) => ({
        ...stroke,
        points: stroke.points.map((point) => ({ ...point, x: point.x * scale, y: point.y * scale })),
      }))

      // במסך חד יש כמה פיקסלים לכל יחידת CSS. בלי זה הקו יוצא מטושטש
      canvas.width = Math.round(width * ratio)
      canvas.height = Math.round(canvas.clientHeight * ratio)
      canvas.getContext('2d')!.scale(ratio, ratio)
      pad.fromData(strokes)
      lastWidth = width
      lastRatio = ratio
    }

    function handleEndStroke() {
      onChange(isTooSmall(pad, canvas.clientWidth) ? '' : pad.toDataURL('image/png'))
    }

    resize()
    pad.addEventListener('endStroke', handleEndStroke)
    // הרוחב משתנה בסיבוב הטלפון, וגם כשמופיע פס גלילה. שינוי זום מגיע רק כאירוע של החלון
    const observer = new ResizeObserver(resize)
    observer.observe(canvas)
    window.addEventListener('resize', resize)

    return () => {
      observer.disconnect()
      window.removeEventListener('resize', resize)
      pad.removeEventListener('endStroke', handleEndStroke)
      pad.off()
    }
  }, [onChange])

  function clear() {
    padRef.current?.clear()
    onChange('')
  }

  return (
    <div className="signature">
      <div className="signature-head">
        <span id="signature-label">חתימה</span>
        <button type="button" onClick={clear}>ניקוי החתימה</button>
      </div>
      <canvas
        id="signature"
        ref={canvasRef}
        className={error ? 'invalid' : undefined}
        tabIndex={-1}
        role="img"
        aria-labelledby="signature-label"
        aria-describedby="signature-error"
      />
      <p id="signature-error" className="error" aria-live="polite">{error}</p>
    </div>
  )
}

// נגיעה בטעות משאירה נקודה, והיא לא נחשבת חתימה
function isTooSmall(pad: SignaturePad, canvasWidth: number) {
  const points = pad.toData().flatMap((stroke) => stroke.points)
  const xs = points.map((point) => point.x)
  const ys = points.map((point) => point.y)
  const size = Math.max(Math.max(...xs) - Math.min(...xs), Math.max(...ys) - Math.min(...ys))
  return size < canvasWidth * 0.05
}
