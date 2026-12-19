import { useCallback, useEffect, useRef, useState } from 'react'
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { getToken } from './api.js'

// Charge des données au démarrage du composant. reload() permet de les relire.
export function useLoad(load, dependencies = []) {
  const [data, setData] = useState(null)
  const [error, setError] = useState('')

  const reload = useCallback(async () => {
    try {
      setData(await load())
      setError('')
    } catch (e) {
      setError(e.message)
    }
  }, dependencies)

  useEffect(() => { reload() }, [reload])

  return { data, error, reload }
}

// Exécute une action (bouton, formulaire) et garde le message à afficher.
export function useAction() {
  const [message, setMessage] = useState(null) // { type: 'ok' | 'error', text }
  const [busy, setBusy] = useState(false)

  async function run(action, successText) {
    setBusy(true)
    setMessage(null)
    try {
      const result = await action()
      const text = typeof successText === 'function' ? successText(result) : successText
      if (text) setMessage({ type: 'ok', text })
      return true
    } catch (e) {
      setMessage({ type: 'error', text: e.message })
      return false
    } finally {
      setBusy(false)
    }
  }

  return { run, busy, message }
}

// Connexion SignalR. onChange est appelé à chaque événement "RequestChanged".
// Renvoie l'état de la connexion : connecting, connected, reconnecting ou disconnected
export function useRequestsHub(onChange) {
  const [status, setStatus] = useState('connecting')
  const [attempt, setAttempt] = useState(0) // changer cette valeur relance une connexion

  // useRef : le Hub garde une seule connexion, mais appelle toujours la dernière version de onChange
  const callback = useRef(onChange)
  callback.current = onChange

  useEffect(() => {
    let active = true
    const update = (value) => { if (active) setStatus(value) }

    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/requests', { accessTokenFactory: () => getToken() ?? '' })
      .withAutomaticReconnect() // essaie après 0, 2, 10 et 30 secondes
      .configureLogging(LogLevel.None)
      .build()

    connection.on('RequestChanged', (event) => callback.current(event))
    connection.onreconnecting(() => update('reconnecting'))
    connection.onreconnected(() => {
      update('connected')
      callback.current(null) // des événements ont pu être manqués => on relit les données
    })
    connection.onclose(() => update('disconnected'))

    update('connecting')
    const started = connection.start().then(() => update('connected')).catch(() => update('disconnected'))

    return () => {
      active = false
      started.then(() => connection.stop())
    }
  }, [attempt])

  const reconnect = () => {
    setAttempt((value) => value + 1)
    callback.current(null)
  }

  return { status, reconnect }
}
