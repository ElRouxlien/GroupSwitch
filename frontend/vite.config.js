import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// En développement, Vite transmet les appels /api et /hubs au backend.
// Le navigateur ne voit qu'une seule adresse => pas besoin de configurer CORS.
const backend = process.env.BACKEND_URL ?? 'https://localhost:7259'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    strictPort: true,
    proxy: {
      // secure: false => accepte le certificat de développement de .NET
      '/api': { target: backend, secure: false, changeOrigin: true },
      '/hubs': { target: backend, secure: false, changeOrigin: true, ws: true }, // ws = WebSocket pour SignalR
    },
  },
})
