// השרת מחזיר null בכל שדה שחסר במאגר
export type Vehicle = {
  plate: string
  manufacturer: string | null
  model: string | null
  trim: string | null
  year: number | null
  color: string | null
  fuel: string | null
  testValidUntil: string | null
}

export default function VehicleCard({ vehicle }: { vehicle: Vehicle }) {
  const details = [
    ['מספר רישוי', vehicle.plate],
    ['יצרן', vehicle.manufacturer],
    ['דגם', vehicle.model],
    ['רמת גימור', vehicle.trim],
    ['שנת ייצור', vehicle.year],
    ['צבע', vehicle.color],
    ['סוג דלק', vehicle.fuel],
    ['תוקף טסט', vehicle.testValidUntil && formatDate(vehicle.testValidUntil)],
  ]

  return (
    <dl className="vehicle">
      {details.map(([label, value]) => (
        <div key={label}>
          <dt>{label}</dt>
          <dd><bdi>{value ?? 'לא ידוע'}</bdi></dd>
        </div>
      ))}
    </dl>
  )
}

// מ-2027-12-31 ל-31.12.2027. בלי Date, שעלול להזיז יום לפי אזור הזמן
function formatDate(isoDate: string) {
  return isoDate.split('-').reverse().join('.')
}
