import { useState } from 'react'
import { api } from '../api.js'
import { useAction } from '../hooks.js'
import { Message } from '../components/Ui.jsx'

const FILES = [
  { type: 'students', title: '1. Étudiants', header: 'Matricule;Nom;Prenom;Email;Categories', help: "Les catégories doivent déjà exister. Plusieurs catégories : B2|Allègement" },
  { type: 'groups', title: '2. Blocs et groupes', header: 'Bloc;Groupe;Capacite;PromotionHyperplanning;GroupeHyperplanning', help: "Le bloc est créé s'il n'existe pas. Les 2 dernières colonnes peuvent être vides." },
  { type: 'assignments', title: '3. Affectations', header: 'Matricule;Bloc;Groupe', help: 'Une ligne par bloc suivi par un étudiant.' },
]

function ImportFile({ type, title, header, help }) {
  const [file, setFile] = useState(null)
  const [errors, setErrors] = useState([])
  const { run, busy, message } = useAction()

  async function submit(event) {
    event.preventDefault()
    setErrors([])
    await run(async () => {
      const report = await api.upload(`imports/${type}`, file)
      setErrors(report.errors)
      return report
    }, (r) => `${r.importedCount} ligne(s) importée(s), ${r.errors.length} refusée(s).`)
  }

  return (
    <section className="card">
      <h2>{title}</h2>
      <p>Première ligne : <code>{header}</code></p>
      <p className="empty">{help}</p>
      <form className="row" onSubmit={submit}>
        <input type="file" accept=".csv" aria-label={`Fichier CSV : ${title}`} required onChange={(e) => setFile(e.target.files[0])} />
        <button className="primary" disabled={busy}>{busy ? 'Import en cours…' : 'Importer'}</button>
      </form>
      <Message message={message} />
      {errors.length > 0 && (
        <table>
          <thead><tr><th>Ligne</th><th>Problème</th></tr></thead>
          <tbody>{errors.map((e) => <tr key={e.line}><td>{e.line}</td><td>{e.message}</td></tr>)}</tbody>
        </table>
      )}
    </section>
  )
}

export default function Imports() {
  return (
    <>
      <p>Importez les fichiers dans cet ordre, car ils sont liés par le matricule et les noms des blocs et des groupes. Séparateur point-virgule, encodage UTF-8.</p>
      {FILES.map((f) => <ImportFile key={f.type} {...f} />)}
    </>
  )
}
