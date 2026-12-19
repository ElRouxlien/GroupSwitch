import { useState } from 'react'

const EMPTY = { matricule: '', firstName: '', lastName: '', email: '' }

// Formulaire utilisé pour ajouter ET pour modifier un étudiant
export default function StudentForm({ initial = EMPTY, label, onSubmit, busy }) {
  const [values, setValues] = useState(initial)
  const field = (name) => ({ value: values[name] ?? '', onChange: (e) => setValues({ ...values, [name]: e.target.value }) })

  async function submit(event) {
    event.preventDefault()
    const ok = await onSubmit({ ...values, email: values.email || null })
    if (ok && initial === EMPTY) setValues(EMPTY)
  }

  return (
    <form className="inline" onSubmit={submit}>
      <label>Matricule<input {...field('matricule')} maxLength="20" required /></label>
      <label>Nom<input {...field('lastName')} maxLength="50" required /></label>
      <label>Prénom<input {...field('firstName')} maxLength="50" required /></label>
      <label>E-mail<input type="email" {...field('email')} maxLength="200" /></label>
      <button className="primary" disabled={busy}>{label}</button>
    </form>
  )
}
