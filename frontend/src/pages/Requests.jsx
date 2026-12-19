import { useState } from 'react'
import { api } from '../api.js'
import { useLoad, useRequestsHub } from '../hooks.js'
import { Badge, ErrorText, HubStatus } from '../components/Ui.jsx'
import RequestDetails from '../components/RequestDetails.jsx'
import Exchanges from '../components/Exchanges.jsx'

// Demandes de changement (coordinateur)
export default function Requests() {
  const { data, error, reload } = useLoad(() => api.get('changerequests'))
  const [selectedId, setSelectedId] = useState(null)
  const [onlyPending, setOnlyPending] = useState(true)
  const [version, setVersion] = useState(0)

  // événement SignalR => la liste se met à jour toute seule
  const refresh = () => {
    reload()
    setVersion((v) => v + 1)
  }
  const hub = useRequestsHub(refresh)

  if (error) return <ErrorText text={error} />
  if (!data) return <p>Chargement…</p>

  const visible = data.filter((r) => !onlyPending || r.status === 'Pending')
  const selected = data.find((r) => r.id === selectedId)

  return (
    <>
      <HubStatus hub={hub} />
      <div className="columns">
        <section className="card">
          <div className="row">
            <h2>Demandes</h2>
            <label className="check">
              <input type="checkbox" checked={onlyPending} onChange={(e) => setOnlyPending(e.target.checked)} /> En attente seulement
            </label>
          </div>
          {visible.length === 0 && <p className="empty">Aucune demande à afficher.</p>}
          <ul className="list select">
            {visible.map((r) => (
              <li key={r.id}>
                <button className={r.id === selectedId ? 'item active' : 'item'} onClick={() => setSelectedId(r.id)}>
                  <strong>{r.studentName}</strong> <Badge status={r.status} />
                  <span>{r.studyBlockName} : {r.currentGroupName} → {r.requestedGroupName}</span>
                </button>
              </li>
            ))}
          </ul>
        </section>

        <section className="card">
          {selected
            ? <RequestDetails key={`${selected.id}-${selected.status}`} request={selected} onDone={refresh} />
            : <p className="empty">Choisissez une demande pour voir le motif, l'analyse et les solutions.</p>}
        </section>
      </div>

      <Exchanges version={version} onDone={refresh} />
    </>
  )
}
