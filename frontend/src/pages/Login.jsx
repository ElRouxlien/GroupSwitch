import { useState } from 'react'
import { api } from '../api.js'
import { ErrorText } from '../components/Ui.jsx'

export default function Login({ onLogin, info }) {
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState('')

  async function submit(event) {
    event.preventDefault() // ne pas recharger la page
    try {
      onLogin(await api.login(username, password))
    } catch (e) {
      // le backend ne dit pas si c'est le nom ou le mot de passe qui est faux
      setError(e.message === 'Invalid user credentials' ? "Nom d'utilisateur ou mot de passe incorrect" : e.message)
    }
  }

  return (
    <main className="login">
      <form className="card" onSubmit={submit}>
        <h1>GroupSwitch</h1>
        <p>Groupes et demandes de changement</p>
        {info && <p className="message error">{info}</p>}
        <label>Nom d'utilisateur
          <input value={username} onChange={(e) => setUsername(e.target.value)} autoComplete="username" required />
        </label>
        <label>Mot de passe
          <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} autoComplete="current-password" required />
        </label>
        <ErrorText text={error} />
        <button className="primary">Se connecter</button>
      </form>
    </main>
  )
}
