import { Link } from 'react-router-dom'

export default function NotFoundPage() {
  return (
    <section className="card">
      <h1>הדף לא נמצא</h1>
      <Link to="/">חזרה לקליטת רכב</Link>
    </section>
  )
}
