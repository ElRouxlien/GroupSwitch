import { useState } from 'react'
import { api } from '../api.js'
import { useAction, useLoad } from '../hooks.js'
import { Message } from './Ui.jsx'

// Échanges en chaîne proposés par le backend, pour un bloc
export default function Exchanges({ version, onDone }) {
  const blocks = useLoad(() => api.get('studyblocks'))
  const [blockId, setBlockId] = useState('')
  const [hidden, setHidden] = useState([]) // propositions écartées par le coordinateur
  const { run, busy, message } = useAction()

  const currentId = blockId || blocks.data?.[0]?.id
  const proposals = useLoad(() => (currentId ? api.get(`exchanges/block/${currentId}`) : []), [currentId, version])

  const keyOf = (proposal) => proposal.moves.map((m) => m.requestId).join('-')
  const visible = (proposals.data ?? []).filter((p) => !hidden.includes(keyOf(p)))

  async function apply(proposal) {
    const ok = await run(() => api.post('exchanges/apply', { requestIds: proposal.moves.map((m) => m.requestId) }),
      `Échange appliqué pour ${proposal.moves.length} étudiants.`)
    if (ok) onDone()
  }

  return (
    <section className="card">
      <div className="row">
        <h2>Échanges en chaîne</h2>
        <select aria-label="Bloc" value={currentId ?? ''} onChange={(e) => setBlockId(e.target.value)}>
          {blocks.data?.map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}
        </select>
      </div>
      <Message message={message} />
      {visible.length === 0 && <p className="empty">Aucun échange possible avec les demandes en attente de ce bloc.</p>}
      {visible.map((proposal) => (
        <div key={keyOf(proposal)} className="solution">
          <table>
            <thead><tr><th>Étudiant</th><th>Avant</th><th>Après</th></tr></thead>
            <tbody>
              {proposal.moves.map((m) => <tr key={m.requestId}><td>{m.studentName}</td><td>{m.fromGroupName}</td><td>{m.toGroupName}</td></tr>)}
            </tbody>
          </table>
          <div className="row">
            <button className="primary" disabled={busy} onClick={() => apply(proposal)}>Valider l'échange</button>
            <button onClick={() => setHidden([...hidden, keyOf(proposal)])}>Écarter</button>
            <span className="empty">Écarter laisse les demandes en attente.</span>
          </div>
        </div>
      ))}
    </section>
  )
}
