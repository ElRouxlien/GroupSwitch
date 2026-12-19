import { useState } from 'react'
import { api } from '../api.js'
import { useAction, useLoad } from '../hooks.js'
import { ErrorText, Message } from '../components/Ui.jsx'
import Schedule from '../components/Schedule.jsx'
import StudentForm from '../components/StudentForm.jsx'
import StudentDetails from '../components/StudentDetails.jsx'

export default function Students() {
  const students = useLoad(() => api.get('students'))
  const categories = useLoad(() => api.get('categories'))
  const blocks = useLoad(() => api.get('studyblocks'))
  const { run, busy, message } = useAction()
  const [search, setSearch] = useState('')
  const [selectedId, setSelectedId] = useState(null)
  const [categoryName, setCategoryName] = useState('')

  if (students.error) return <ErrorText text={students.error} />
  if (!students.data || !categories.data || !blocks.data) return <p>Chargement…</p>

  const visible = students.data.filter((s) =>
    `${s.lastName} ${s.firstName} ${s.matricule}`.toLowerCase().includes(search.toLowerCase()))
  const selected = students.data.find((s) => s.id === selectedId)
  const reload = () => { students.reload(); blocks.reload() }

  async function addStudent(values) {
    const ok = await run(() => api.post('students', values), `${values.firstName} ${values.lastName} est ajouté.`)
    if (ok) students.reload()
    return ok
  }

  async function addCategory(event) {
    event.preventDefault()
    if (await run(() => api.post('categories', { name: categoryName }), 'Catégorie ajoutée.')) {
      setCategoryName('')
      categories.reload()
    }
  }

  async function removeCategory(category) {
    if (!window.confirm(`Supprimer la catégorie ${category.name} pour tous les étudiants ?`)) return
    if (await run(() => api.delete(`categories/${category.id}`), 'Catégorie supprimée.')) {
      categories.reload()
      students.reload()
    }
  }

  return (
    <>
      <section className="card">
        <h2>Ajouter un étudiant</h2>
        <StudentForm label="Ajouter" onSubmit={addStudent} busy={busy} />
        <h3>Catégories virtuelles</h3>
        <form className="inline" onSubmit={addCategory}>
          {categories.data.map((c) => (
            <span key={c.id} className="tag">{c.name}
              <button type="button" className="link" aria-label={`Supprimer la catégorie ${c.name}`} onClick={() => removeCategory(c)}>×</button>
            </span>
          ))}
          <label>Nouvelle catégorie<input value={categoryName} onChange={(e) => setCategoryName(e.target.value)} maxLength="100" required /></label>
          <button>Ajouter la catégorie</button>
        </form>
        <Message message={message} />
      </section>

      <div className="columns">
        <section className="card">
          <div className="row">
            <h2>{visible.length} étudiant(s)</h2>
            <input type="search" aria-label="Rechercher un étudiant" placeholder="Nom ou matricule" value={search} onChange={(e) => setSearch(e.target.value)} />
          </div>
          {visible.length === 0 && <p className="empty">Aucun étudiant trouvé.</p>}
          <ul className="list select scroll">
            {visible.map((s) => (
              <li key={s.id}>
                <button className={s.id === selectedId ? 'item active' : 'item'} onClick={() => setSelectedId(s.id)}>
                  <strong>{s.lastName} {s.firstName}</strong> <span>{s.matricule}</span>
                  <span>{s.assignments.map((a) => `${a.studyBlockName} ${a.groupName}`).join(', ') || 'Sans groupe'}</span>
                </button>
              </li>
            ))}
          </ul>
        </section>

        <section className="card">
          {selected
            ? <StudentDetails key={selected.id} student={selected} categories={categories.data} blocks={blocks.data} onChange={reload} onDeleted={() => { setSelectedId(null); reload() }} />
            : <p className="empty">Choisissez un étudiant pour gérer ses groupes, ses catégories et son compte.</p>}
        </section>
      </div>

      {selected && (
        <section className="card">
          <h2>Horaire de {selected.firstName} {selected.lastName}</h2>
          {/* la clé change avec les groupes => l'horaire est relu après un changement */}
          <ScheduleOf student={selected} />
        </section>
      )}
    </>
  )
}

function ScheduleOf({ student }) {
  return <Schedule key={`${student.id}-${student.assignments.map((a) => a.groupId).join('-')}`} url={`schedules/student/${student.id}`} />
}
