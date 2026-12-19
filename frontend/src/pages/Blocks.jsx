import { useState } from 'react'
import { api } from '../api.js'
import { useAction, useLoad } from '../hooks.js'
import { ErrorText, Message } from '../components/Ui.jsx'

// Formulaire d'un bloc ou d'un groupe (avec capacité si withCapacity)
function NameForm({ initial, withCapacity, scheduleLabel, label, onSubmit }) {
  const empty = { name: '', scheduleName: '', capacity: 20 }
  const [values, setValues] = useState(initial ?? empty)
  const field = (name) => ({ value: values[name] ?? '', onChange: (e) => setValues({ ...values, [name]: e.target.value }) })

  async function submit(event) {
    event.preventDefault()
    const body = { name: values.name, scheduleName: values.scheduleName || null }
    if (withCapacity) body.capacity = Number(values.capacity)
    if (await onSubmit(body) && !initial) setValues(empty)
  }

  return (
    <form className="inline" onSubmit={submit}>
      <label>Nom<input {...field('name')} maxLength="100" required /></label>
      {withCapacity && <label>Capacité<input type="number" min="1" {...field('capacity')} required /></label>}
      <label>{scheduleLabel}<input {...field('scheduleName')} maxLength="100" /></label>
      <button>{label}</button>
    </form>
  )
}

function Block({ block, categories, onChange }) {
  const { run, busy, message } = useAction()
  const [eligible, setEligible] = useState('')
  const [excluded, setExcluded] = useState([])
  const [seed, setSeed] = useState('')
  const [unplaced, setUnplaced] = useState([])

  async function act(action, text) {
    const ok = await run(action, text)
    if (ok) onChange()
    return ok
  }

  const download = (format, groupId) =>
    run(() => api.download(`exports/block/${block.id}/${format}${groupId ? `?groupId=${groupId}` : ''}`), (name) => `${name} est téléchargé.`)

  async function distribute(event) {
    event.preventDefault()
    const body = { eligibleCategoryId: Number(eligible), excludedCategoryIds: excluded, seed: seed === '' ? null : Number(seed) }
    await act(async () => {
      const result = await api.post(`distributions/block/${block.id}`, body)
      setUnplaced(result.unplaced)
      return result
    }, (r) => `${r.assignments.length} étudiant(s) répartis (seed ${r.seed}).`)
  }

  return (
    <section className="card">
      <div className="row">
        <h2>{block.name}</h2>
        <button disabled={busy} onClick={() => download('csv')}>Exporter en CSV</button>
        <button disabled={busy} onClick={() => download('pdf')}>Exporter en PDF</button>
      </div>
      <Message message={message} />
      {busy && <p role="status">En cours…</p>}

      <table>
        <thead><tr><th>Groupe</th><th>Étudiants</th><th>Groupe Hyperplanning</th><th>Export</th></tr></thead>
        <tbody>
          {block.groups.map((g) => (
            <tr key={g.id}>
              <td>{g.name}</td>
              <td>{g.studentCount} / {g.capacity}</td>
              <td>{g.scheduleName ?? 'non configuré'}</td>
              <td>
                <button className="link" onClick={() => download('csv', g.id)}>CSV</button>{' '}
                <button className="link" onClick={() => download('pdf', g.id)}>PDF</button>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      {block.groups.length === 0 && <p className="empty">Pas encore de groupe.</p>}

      <details>
        <summary>Ajouter ou modifier un groupe</summary>
        <h4>Nouveau groupe</h4>
        <NameForm withCapacity scheduleLabel="Nom dans Hyperplanning (ex : 1)" label="Ajouter"
          onSubmit={(body) => act(() => api.post(`studyblocks/${block.id}/groups`, body), 'Groupe ajouté.')} />
        {block.groups.map((g) => (
          <div key={g.id}>
            <h4>{g.name}</h4>
            <NameForm initial={g} withCapacity scheduleLabel="Nom dans Hyperplanning" label="Enregistrer"
              onSubmit={(body) => act(() => api.put(`studyblocks/groups/${g.id}`, body), 'Groupe modifié.')} />
          </div>
        ))}
        <h4>Bloc</h4>
        <NameForm initial={block} scheduleLabel="Promotion Hyperplanning (ex : IODA B2)" label="Enregistrer"
          onSubmit={(body) => act(() => api.put(`studyblocks/${block.id}`, body), 'Bloc modifié.')} />
      </details>

      <details>
        <summary>Répartition initiale</summary>
        <form className="inline" onSubmit={distribute}>
          <label>Étudiants à répartir
            <select value={eligible} onChange={(e) => setEligible(e.target.value)} required>
              <option value="">Choisir une catégorie…</option>
              {categories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
            </select>
          </label>
          <fieldset>
            <legend>Ne pas répartir</legend>
            {categories.filter((c) => String(c.id) !== eligible).map((c) => (
              <label key={c.id} className="check">
                <input type="checkbox" checked={excluded.includes(c.id)}
                  onChange={(e) => setExcluded(e.target.checked ? [...excluded, c.id] : excluded.filter((id) => id !== c.id))} /> {c.name}
              </label>
            ))}
          </fieldset>
          <label>Seed (facultatif)<input type="number" value={seed} onChange={(e) => setSeed(e.target.value)} /></label>
          <button className="primary" disabled={busy}>Répartir</button>
        </form>
        {unplaced.length > 0 && <p className="message error">Plus de place pour : {unplaced.map((s) => s.studentName).join(', ')}</p>}
      </details>

      <h3>Horaires Hyperplanning</h3>
      <div className="row">
        <span>
          {block.scheduleName ? `Promotion ${block.scheduleName}. ` : 'Promotion non configurée. '}
          {block.scheduleUpdatedAt ? `Récupérés le ${new Date(block.scheduleUpdatedAt).toLocaleString('fr-BE')}.` : 'Jamais récupérés.'}
        </span>
        <button disabled={busy || !block.scheduleName}
          onClick={() => act(() => api.post(`schedules/block/${block.id}/refresh`), (r) => `${r.sessionCount} séances récupérées depuis Hyperplanning.`)}>
          Récupérer les horaires
        </button>
      </div>
      {block.scheduleUpdatedAt && <BlockSessions key={block.scheduleUpdatedAt} blockId={block.id} />}
    </section>
  )
}

// données récupérées, affichées seulement quand on ouvre le panneau
function BlockSessions({ blockId }) {
  const [open, setOpen] = useState(false)
  const sessions = useLoad(() => (open ? api.get(`schedules/block/${blockId}`) : []), [open])

  return (
    <details onToggle={(e) => setOpen(e.currentTarget.open)}>
      <summary>Voir les séances récupérées</summary>
      <ErrorText text={sessions.error} />
      <div className="scroll">
        <table>
          <thead><tr><th>Date</th><th>Heures</th><th>Matière</th><th>Groupe</th><th>Professeur</th><th>Local</th></tr></thead>
          <tbody>
            {sessions.data?.map((s) => (
              <tr key={s.id}>
                <td>{new Date(s.start).toLocaleDateString('fr-BE', { weekday: 'short', day: '2-digit', month: '2-digit', year: 'numeric' })}</td>
                <td>{s.start.slice(11, 16)} – {s.end.slice(11, 16)}</td>
                <td>{s.subject}</td><td>{s.groupName ?? 'tous'}</td><td>{s.teacher}</td><td>{s.room}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </details>
  )
}

export default function Blocks() {
  const blocks = useLoad(() => api.get('studyblocks'))
  const categories = useLoad(() => api.get('categories'))
  const { run, message } = useAction()

  if (blocks.error) return <ErrorText text={blocks.error} />
  if (!blocks.data || !categories.data) return <p>Chargement…</p>

  async function addBlock(body) {
    const ok = await run(() => api.post('studyblocks', body), 'Bloc ajouté.')
    if (ok) blocks.reload()
    return ok
  }

  return (
    <>
      {blocks.data.map((b) => <Block key={b.id} block={b} categories={categories.data} onChange={blocks.reload} />)}
      <section className="card">
        <h2>Nouveau bloc</h2>
        <NameForm scheduleLabel="Promotion Hyperplanning (ex : IODA B2)" label="Ajouter le bloc" onSubmit={addBlock} />
        <Message message={message} />
      </section>
    </>
  )
}
