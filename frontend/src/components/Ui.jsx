// Petits composants réutilisés dans plusieurs pages

export function Message({ message }) {
  if (!message) return null
  return <p className={`message ${message.type}`} role={message.type === 'error' ? 'alert' : 'status'}>{message.text}</p>
}

export const ErrorText = ({ text }) => <Message message={text ? { type: 'error', text } : null} />

const STATUS = {
  Pending: ['En attente', 'wait'],
  Accepted: ['Acceptée', 'ok'],
  Refused: ['Refusée', 'bad'],
  Compatible: ['Compatible', 'ok'],
  ToCheck: ['À vérifier', 'wait'],
  Incompatible: ['Incompatible', 'bad'],
  Satisfied: ['Respecté', 'ok'],
  NotSatisfied: ['Non respecté', 'bad'],
}

export function Badge({ status }) {
  const [text, color] = STATUS[status] ?? [status, 'wait']
  return <span className={`badge ${color}`}>{text}</span>
}

export function HubStatus({ hub }) {
  const texts = {
    connecting: 'Connexion au temps réel…',
    connected: 'Mises à jour en direct',
    reconnecting: 'Connexion perdue, nouvelle tentative…',
    disconnected: 'Mises à jour en direct coupées',
  }
  return (
    <p className={`hub ${hub.status}`} role="status">
      {texts[hub.status]}
      {hub.status === 'disconnected' && <button className="link" onClick={hub.reconnect}>Reconnecter</button>}
    </p>
  )
}
