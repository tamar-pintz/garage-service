// אייקוני קו קטנים. מצוירים בקוד, בלי ספרייה ובלי קבצים מבחוץ
const paths = {
  search: 'M11 4a7 7 0 1 0 0 14 7 7 0 0 0 0-14M16 16l4.5 4.5',
  fault: 'M12 4 2.8 19.5h18.4zM12 10v4.5M12 17v.1',
  treatment: 'M20 7.5a5 5 0 0 1-6.6 5.6L7 19.5a1.8 1.8 0 0 1-2.5-2.5l6.4-6.4A5 5 0 0 1 16.5 4L13.8 6.7l.6 2.9 2.9.6z',
  signature: 'M4 20l1-4L16 5l3 3L8 19zM13 20h7',
  save: 'M5 12.5l4.5 4.5L19.5 7',
}

export default function Icon({ name }: { name: keyof typeof paths }) {
  return (
    <svg className="icon" viewBox="0 0 24 24" aria-hidden="true">
      <path d={paths[name]} />
    </svg>
  )
}
