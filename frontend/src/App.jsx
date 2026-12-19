import { useEffect, useState } from 'react'
import { clearToken, getToken, readUser, saveToken, setOnSessionExpired } from './api.js'
import Login from './pages/Login.jsx'
import StudentHome from './pages/StudentHome.jsx'
import Requests from './pages/Requests.jsx'
import Students from './pages/Students.jsx'
import Blocks from './pages/Blocks.jsx'
import Imports from './pages/Imports.jsx'

const PAGES = [
  { name: 'Demandes', component: Requests },
  { name: 'Étudiants', component: Students },
  { name: 'Blocs et groupes', component: Blocks },
  { name: 'Import', component: Imports },
]

export default function App() {
  const [user, setUser] = useState(() => readUser(getToken() ?? ''))
  const [info, setInfo] = useState('')
  const [page, setPage] = useState(PAGES[0])

  function logout(text = '') {
    clearToken() // on supprime les informations de connexion gardées par le navigateur
    setUser(null)
    setInfo(text)
    setPage(PAGES[0])
  }

  useEffect(() => setOnSessionExpired(() => logout('Votre session a expiré, reconnectez-vous.')), [])

  function login(token) {
    saveToken(token)
    setUser(readUser(token))
    setInfo('')
  }

  if (!user) return <Login onLogin={login} info={info} />

  // Le menu dépend du rôle pour le confort. La vraie protection est dans le backend.
  const isCoordinator = user.role === 'Coordinator'
  const Page = page.component

  return (
    <>
      <header>
        <span className="brand">GroupSwitch</span>
        {isCoordinator && (
          <nav>
            {PAGES.map((p) => (
              <button key={p.name} className={p === page ? 'active' : ''} aria-current={p === page ? 'page' : undefined}
                onClick={() => setPage(p)}>{p.name}</button>
            ))}
          </nav>
        )}
        <span className="user">{user.name}</span>
        <button onClick={() => logout()}>Se déconnecter</button>
      </header>
      <main>{isCoordinator ? <Page /> : <StudentHome />}</main>
    </>
  )
}
