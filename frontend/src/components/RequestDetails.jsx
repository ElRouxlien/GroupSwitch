import { api } from '../api.js'
import { useAction, useLoad } from '../hooks.js'
import { Badge, ErrorText, Message } from './Ui.jsx'

// une liste de textes de l'analyse, cachée si elle est vide
function TextList({ title, items }) {
  if (items.length === 0) return null
  return (
    <>
      <dt>{title}</dt>
      {items.map((text) => <dd key={text}>{text}</dd>)}
    </>
  )
}

function Analysis({ analysis }) {
  const kind = (mandatory) => (mandatory ? 'impératif' : 'préférence')
  return (
    <dl className="analysis">
      <dt>Résumé</dt>
      <dd>{analysis.summary}</dd>
      <TextList title="Contraintes impératives" items={analysis.constraints} />
      <TextList title="Préférences" items={analysis.preferences} />
      <TextList title="Critères vérifiés par le programme" items={[
        ...analysis.avoidSlots.map((s) => `Éviter le ${s.day} de ${s.from} à ${s.to} (${kind(s.mandatory)})`),
        ...analysis.activities.map((a) => `Pouvoir suivre ${a.name} (${kind(a.mandatory)})`),
      ]} />
      <TextList title="Points à vérifier" items={analysis.pointsToCheck} />
      <TextList title="Informations manquantes" items={analysis.missingInformation} />
    </dl>
  )
}

function Solution({ solution }) {
  return (
    <li className="solution">
      <div className="row">
        <strong>{solution.groupName}</strong>
        <Badge status={solution.verdict} />
        <span>{solution.type === 'Exchange' ? `échange à ${solution.exchange.length}` : 'changement direct'}{solution.isRequestedGroup ? ', groupe souhaité' : ''}</span>
      </div>
      <table>
        <tbody>
          {solution.checks.map((c) => (
            <tr key={c.label}>
              <td>{c.label}{!c.mandatory && ' (préférence)'}</td>
              <td><Badge status={c.status} /></td>
              <td>{c.detail}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </li>
  )
}

// Fiche d'une demande : motif, analyse IA, solutions candidates, décision
export default function RequestDetails({ request, onDone }) {
  const pending = request.status === 'Pending'

  // 404 = pas encore d'analyse, ce n'est pas une erreur
  const analysis = useLoad(() => api.get(`changerequests/${request.id}/analysis`).catch(() => null), [request.id])
  const solutions = useLoad(() => (pending ? api.get(`changerequests/${request.id}/solutions`) : []), [request.id])
  const ai = useAction()
  const decision = useAction()

  async function analyze() {
    const ok = await ai.run(() => api.post(`changerequests/${request.id}/analysis`))
    if (ok) {
      analysis.reload()
      solutions.reload() // les critères ont changé => on refait la recherche
    }
  }

  async function decide(action) {
    const ok = await decision.run(() => api.post(`changerequests/${request.id}/${action}`))
    if (ok) onDone()
  }

  return (
    <>
      <div className="row">
        <h2>{request.studentName}</h2>
        <Badge status={request.status} />
      </div>
      <p>{request.studyBlockName} : {request.currentGroupName} → {request.requestedGroupName}</p>
      <blockquote>{request.reason}</blockquote>

      {pending && (
        <div className="row">
          <button className="primary" disabled={decision.busy} onClick={() => decide('accept')}>Accepter</button>
          <button className="danger" disabled={decision.busy} onClick={() => decide('refuse')}>Refuser</button>
        </div>
      )}
      <Message message={decision.message} />

      <h3>Analyse du motif par l'IA</h3>
      {analysis.data ? <Analysis analysis={analysis.data} /> : <p className="empty">Pas encore d'analyse. La demande peut être traitée sans elle.</p>}
      <Message message={ai.message} />
      <button disabled={ai.busy} onClick={analyze}>{ai.busy ? 'Analyse en cours…' : analysis.data ? "Refaire l'analyse" : 'Analyser le motif'}</button>

      {pending && (
        <>
          <h3>Solutions possibles</h3>
          <ErrorText text={solutions.error} />
          {solutions.data?.length === 0 && <p className="empty">Aucun autre groupe dans ce bloc.</p>}
          <ul className="list">
            {solutions.data?.map((s) => <Solution key={`${s.type}-${s.groupId}`} solution={s} />)}
          </ul>
        </>
      )}
    </>
  )
}
