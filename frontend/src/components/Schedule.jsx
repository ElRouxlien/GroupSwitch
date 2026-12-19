import { useState } from 'react'
import { api } from '../api.js'
import { useLoad } from '../hooks.js'
import { ErrorText } from './Ui.jsx'

const DAY = 24 * 60 * 60 * 1000

function mondayOf(date) {
  const monday = new Date(date.getFullYear(), date.getMonth(), date.getDate())
  monday.setDate(monday.getDate() - ((monday.getDay() + 6) % 7)) // getDay : 0 = dimanche
  return monday
}

const hour = (text) => text.slice(11, 16) // "2026-10-05T08:00:00" => "08:00"
const dayLabel = (date) => date.toLocaleDateString('fr-BE', { weekday: 'long', day: 'numeric', month: 'long' })

// Horaire d'un étudiant, semaine par semaine. url : "schedules/mine" ou "schedules/student/3"
// Les conflits sont calculés par le backend, ici on ne fait que les afficher.
export default function Schedule({ url }) {
  const sessions = useLoad(() => api.get(url), [url])
  const conflicts = useLoad(() => api.get(`${url}/conflicts`), [url])
  const [monday, setMonday] = useState(mondayOf(new Date()))

  if (sessions.error) return <ErrorText text={sessions.error} />
  if (!sessions.data || !conflicts.data) return <p>Chargement…</p>
  if (sessions.data.length === 0) return <p className="empty">Aucun horaire. Le coordinateur doit d'abord récupérer les horaires Hyperplanning.</p>

  const conflictIds = new Set(conflicts.data.flatMap((c) => [c.first.id, c.second.id]))
  const nextConflict = conflicts.data.find((c) => new Date(c.first.start) >= monday) ?? conflicts.data[0]
  const move = (weeks) => { const date = new Date(monday); date.setDate(date.getDate() + weeks * 7); setMonday(date) }

  // du lundi au vendredi, et le samedi seulement s'il y a cours
  const days = [0, 1, 2, 3, 4, 5].map((i) => {
    const date = new Date(monday.getFullYear(), monday.getMonth(), monday.getDate() + i)
    const list = sessions.data.filter((s) => {
      const start = new Date(s.start)
      return start >= date && start - date < DAY && start.getDate() === date.getDate()
    })
    return { date, list }
  }).filter((d, i) => i < 5 || d.list.length > 0)

  return (
    <div>
      <div className="row">
        <button onClick={() => move(-1)} aria-label="Semaine précédente">←</button>
        <strong>Semaine du {monday.toLocaleDateString('fr-BE', { day: 'numeric', month: 'long', year: 'numeric' })}</strong>
        <button onClick={() => move(1)} aria-label="Semaine suivante">→</button>
        {conflicts.data.length === 0
          ? <span className="badge ok">Aucun conflit d'horaire</span>
          : <>
              <span className="badge bad">{conflicts.data.length} conflit(s) au total</span>
              <button className="link" onClick={() => setMonday(mondayOf(new Date(nextConflict.first.start)))}>Voir un conflit</button>
            </>}
      </div>

      <div className="week">
        {days.map(({ date, list }) => (
          <section key={date.toISOString()}>
            <h4>{dayLabel(date)}</h4>
            {list.length === 0 && <p className="empty">Pas de cours</p>}
            {list.map((s) => (
              <article key={s.id} className={conflictIds.has(s.id) ? 'course conflict' : 'course'}>
                <span className="hour">{hour(s.start)} – {hour(s.end)}</span>
                <strong>{s.subject}</strong>
                <span>{s.studyBlockName}{s.groupName ? `, groupe ${s.groupName}` : ', tout le bloc'}</span>
                {s.room && <span>{s.room}</span>}
                {conflictIds.has(s.id) && <span className="conflict-text">Conflit</span>}
              </article>
            ))}
          </section>
        ))}
      </div>
    </div>
  )
}
