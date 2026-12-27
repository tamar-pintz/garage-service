import { monthName } from '../format'

// month בתבנית yyyy-MM
export type MonthCount = { month: string; serviceCount: number }

// יותר מזה לא נכנס ברוחב טלפון
const maxMonths = 12

// months ריק בזמן טעינה: המקום נשמר, והדף לא קופץ בהחלפת תקופה
export default function MonthlyChart({ months, isPartial }: { months: MonthCount[]; isPartial: boolean }) {
  const shown = months.slice(-maxMonths)
  const highest = Math.max(1, ...shown.map((month) => month.serviceCount))

  return (
    <>
      <h2>טיפולים לפי חודש</h2>
      <ol className="months" aria-label="מספר הטיפולים בכל חודש">
        {shown.map(({ month, serviceCount }, index) => (
          <li key={month}>
            <span className="visually-hidden">{monthName(month, 'long')} {month.slice(0, 4)}: {serviceCount} טיפולים</span>
            <div className="month-plot" aria-hidden="true">
              <strong>{serviceCount}</strong>
              <div className="month-bar" style={{ flexBasis: `${(serviceCount / highest) * 100}%` }} />
            </div>
            <span aria-hidden="true">{monthName(month, 'short')}</span>
            {/* השנה מוצגת רק כשהיא מתחלפת */}
            <span aria-hidden="true">{index === 0 || month.endsWith('-01') ? month.slice(0, 4) : ''}</span>
          </li>
        ))}
      </ol>
      {(isPartial || months.length > maxMonths) && (
        <p className="months-note">
          {isPartial && 'נספרים רק טיפולים מהתקופה שנבחרה. '}
          {months.length > maxMonths && `מוצגים ${maxMonths} החודשים האחרונים.`}
        </p>
      )}
    </>
  )
}
