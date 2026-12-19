import { useState } from 'react'
import { api } from '../api.js'
import { useAction, useLoad, useRequestsHub } from '../hooks.js'
import { Badge, ErrorText, HubStatus, Message } from '../components/Ui.jsx'
import Schedule from '../components/Schedule.jsx'

export default function StudentHome() {
  const assignments = useLoad(() => api.get('assignments/mine'))
  const requests = useLoad(() => api.get('changerequests/mine'))
  const blocks = useLoad(() => api.get('studyblocks'))
  const [scheduleVersion, setScheduleVersion] = useState(0)
  const { run, busy, message } = useAction()
  const [groupId, setGroupId] = useState('')
  const [reason, setReason] = useState('')

  // le coordinateur a traité une demande => on relit les données, sans recharger la page
  const hub = useRequestsHub(() => {
    assignments.reload()
    requests.reload()
    blocks.reload()
    setScheduleVersion((v) => v + 1)
  })

  if (assignments.error) return <ErrorText text={assignments.error} />
  if (!assignments.data || !requests.data || !blocks.data) return <p>Chargement…</p>

  // groupes possibles : même bloc qu'une affectation, sauf le groupe actuel
  const choices = assignments.data.flatMap((a) =>
    (blocks.data.find((b) => b.id === a.studyBlockId)?.groups ?? [])
      .filter((g) => g.id !== a.groupId)
      .map((g) => ({ ...g, label: `${a.studyBlockName} : ${a.groupName} → ${g.name} (${g.studentCount}/${g.capacity})` })))

  async function submit(event) {
    event.preventDefault()
    const ok = await run(() => api.post('changerequests', { requestedGroupId: Number(groupId), reason }), 'Votre demande est envoyée.')
    if (ok) {
      setGroupId('')
      setReason('')
      requests.reload()
    }
  }

  return (
    <>
      <HubStatus hub={hub} />
      <div className="columns">
        <section className="card">
          <h2>Mes groupes</h2>
          {assignments.data.length === 0 && <p className="empty">Vous n'êtes encore dans aucun groupe.</p>}
          <ul className="list">
            {assignments.data.map((a) => <li key={a.id}><strong>{a.studyBlockName}</strong> {a.groupName}</li>)}
          </ul>

          <h2>Demander un changement</h2>
          <form onSubmit={submit}>
            <label>Changement souhaité
              <select value={groupId} onChange={(e) => setGroupId(e.target.value)} required>
                <option value="">Choisir un groupe…</option>
                {choices.map((g) => <option key={g.id} value={g.id}>{g.label}</option>)}
              </select>
            </label>
            <label>Motif
              <textarea value={reason} onChange={(e) => setReason(e.target.value)} rows="4" maxLength="1000" required
                placeholder="Ex : je voudrais éviter le mercredi après-midi…" />
            </label>
            <Message message={message} />
            <button className="primary" disabled={busy}>Envoyer la demande</button>
          </form>
        </section>

        <section className="card">
          <h2>Mes demandes</h2>
          {requests.data.length === 0 && <p className="empty">Aucune demande pour le moment.</p>}
          <ul className="list">
            {requests.data.map((r) => (
              <li key={r.id}>
                <Badge status={r.status} /> <strong>{r.studyBlockName}</strong> {r.currentGroupName} → {r.requestedGroupName}
                <p className="reason">{r.reason}</p>
              </li>
            ))}
          </ul>
        </section>
      </div>

      <section className="card">
        <h2>Mon horaire</h2>
        <Schedule key={scheduleVersion} url="schedules/mine" />
      </section>
    </>
  )
}
