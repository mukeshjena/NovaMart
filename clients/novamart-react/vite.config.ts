import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// DEV PROXY: the browser talks only to Vite, and Vite forwards API calls to the gateway.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': 'http://localhost:5000',
      '/graphql': 'http://localhost:5000',
      '/hubs': { target: 'http://localhost:5000', ws: true },
    },
  },
})
