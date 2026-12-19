// Tous les appels HTTP vers le backend passent par ce fichier.

const TOKEN_KEY = 'groupswitch-token'

// sessionStorage : le token disparaît quand on ferme l'onglet (risques expliqués dans le README)
export const getToken = () => sessionStorage.getItem(TOKEN_KEY)
export const saveToken = (token) => sessionStorage.setItem(TOKEN_KEY, token)
export const clearToken = () => sessionStorage.removeItem(TOKEN_KEY)

// Lit le contenu du token pour l'AFFICHAGE seulement (nom, menu selon le rôle).
// Modifier ces valeurs dans le navigateur ne donne aucun droit : le backend vérifie la signature.
export function readUser(token) {
  try {
    const base64 = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')
    const bytes = Uint8Array.from(atob(base64), (c) => c.charCodeAt(0))
    const claims = JSON.parse(new TextDecoder().decode(bytes))
    if (claims.exp * 1000 < Date.now()) return null // expiré

    return {
      name: claims['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name'],
      role: claims['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'],
    }
  } catch {
    return null
  }
}

// App.jsx enregistre ici ce qu'il faut faire quand la session a expiré
let onSessionExpired = () => {}
export const setOnSessionExpired = (action) => { onSessionExpired = action }

async function send(method, url, body) {
  const headers = {}
  const token = getToken()
  if (token) headers.Authorization = `Bearer ${token}`

  // un fichier est envoyé en FormData, le reste en JSON
  if (body !== undefined && !(body instanceof FormData)) {
    headers['Content-Type'] = 'application/json'
    body = JSON.stringify(body)
  }

  let response
  try {
    response = await fetch(`/api/${url}`, { method, headers, body })
  } catch {
    throw new Error('Le serveur ne répond pas')
  }

  if (response.ok) return response

  if (response.status === 401 && token) {
    onSessionExpired()
    throw new Error('Votre session a expiré')
  }
  throw new Error(await readError(response))
}

async function readError(response) {
  if (response.status === 403) return "Vous n'avez pas le droit de faire cette action"

  const text = await response.text()
  // nos contrôleurs renvoient un texte, ASP.NET renvoie un objet JSON quand le body est invalide
  if (text && !text.startsWith('{') && !text.startsWith('<') && response.status < 504) return text
  return response.status >= 500 ? 'Erreur du serveur' : 'Données invalides'
}

async function sendJson(method, url, body) {
  const response = await send(method, url, body)
  const text = await response.text()
  return text ? JSON.parse(text) : null
}

export const api = {
  get: (url) => sendJson('GET', url),
  post: (url, body) => sendJson('POST', url, body),
  put: (url, body) => sendJson('PUT', url, body),
  delete: (url) => sendJson('DELETE', url),

  upload: (url, file) => {
    const form = new FormData()
    form.append('file', file)
    return sendJson('POST', url, form)
  },

  login: async (username, password) => {
    const response = await send('POST', 'auth/login', { username, password })
    return response.text() // le token est renvoyé en texte
  },

  // Un simple lien ne peut pas envoyer le token => on télécharge avec fetch, puis on enregistre le fichier
  download: async (url) => {
    const response = await send('GET', url)
    const disposition = response.headers.get('Content-Disposition') ?? ''
    const name = /filename="?([^";]+)"?/.exec(disposition)?.[1] ?? 'export'

    const link = document.createElement('a')
    link.href = URL.createObjectURL(await response.blob())
    link.download = name
    link.click()
    setTimeout(() => URL.revokeObjectURL(link.href), 1000)
    return name
  },
}
