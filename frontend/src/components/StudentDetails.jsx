import { useState } from 'react'
import { api } from '../api.js'
import { useAction, useLoad } from '../hooks.js'
import { Message } from './Ui.jsx'
import StudentForm from './StudentForm.jsx'

// Fiche d'un étudiant (coordinateur)
export default function StudentDetails({ student, categories, blocks, onChange, onDeleted }) {
  const { run, busy, message } = useAction()
  const users = useLoad(() => api.get('auth/users'))
  const [account, setAccount] = useState({ username: '', password: '' })

  const user = users.data?.find((u) => u.studentId === student.id)

  async function act(action, text) {
    const ok = await run(action, text)
    if (ok) onChange()
    return ok
  }

  // une affectation par bloc : changer celle d'un bloc ne touche pas aux autres
  function changeGroup(block, assignment, groupId) {
    if (groupId) return act(() => api.post('assignments', { studentId: student.id, groupId: Number(groupId) }), `Groupe modifié pour ${block.name}.`)
    return act(() => api.delete(`assignments/${assignment.id}`), `Plus de groupe en ${block.name}.`)
  }

  function toggleCategory(categoryId) {
    const ids = student.categories.map((c) => c.id)
    const next = ids.includes(categoryId) ? ids.filter((id) => id !== categoryId) : [...ids, categoryId]
    return act(() => api.put(`students/${student.id}/categories`, next), 'Catégories modifiées.')
  }

  async function createAccount(event) {
    event.preventDefault()
    const ok = await run(() => api.post('auth/users', { ...account, role: 'Student', studentId: student.id }), 'Compte créé.')
    if (ok) users.reload()
  }

  async function remove() {
    if (!window.confirm(`Supprimer ${student.firstName} ${student.lastName}, ses affectations et ses demandes ?`)) return
    if (await run(() => api.delete(`students/${student.id}`))) onDeleted()
  }

  return (
    <>
      <h2>{student.firstName} {student.lastName}</h2>
      <Message message={message} />
      <StudentForm initial={student} label="Enregistrer" busy={busy}
        onSubmit={({ matricule, firstName, lastName, email }) =>
          act(() => api.put(`students/${student.id}`, { matricule, firstName, lastName, email }), 'Étudiant modifié.')} />

      <h3>Groupes</h3>
      {blocks.map((block) => {
        const assignment = student.assignments.find((a) => a.studyBlockId === block.id)
        return (
          <label key={block.id}>{block.name}
            <select value={assignment?.groupId ?? ''} disabled={busy} onChange={(e) => changeGroup(block, assignment, e.target.value)}>
              <option value="">Pas de groupe</option>
              {block.groups.map((g) => <option key={g.id} value={g.id}>{g.name} ({g.studentCount}/{g.capacity})</option>)}
            </select>
          </label>
        )
      })}

      <h3>Catégories virtuelles</h3>
      <div className="row">
        {categories.map((c) => (
          <label key={c.id} className="check">
            <input type="checkbox" checked={student.categories.some((x) => x.id === c.id)} disabled={busy} onChange={() => toggleCategory(c.id)} /> {c.name}
          </label>
        ))}
      </div>

      <h3>Compte de connexion</h3>
      {user
        ? <p>Nom d'utilisateur : <strong>{user.username}</strong></p>
        : (
          <form className="inline" onSubmit={createAccount}>
            <label>Nom d'utilisateur<input value={account.username} autoComplete="off" maxLength="50" required onChange={(e) => setAccount({ ...account, username: e.target.value })} /></label>
            <label>Mot de passe (8 caractères minimum)<input type="password" value={account.password} autoComplete="new-password" minLength="8" required onChange={(e) => setAccount({ ...account, password: e.target.value })} /></label>
            <button disabled={busy}>Créer le compte</button>
          </form>
        )}

      <h3>Suppression</h3>
      <button className="danger" disabled={busy} onClick={remove}>Supprimer l'étudiant</button>
    </>
  )
}
