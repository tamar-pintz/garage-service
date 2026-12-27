import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [react()],
  server: {
    // בפיתוח: בקשות API עוברות לשרת ה-.NET
    proxy: { '/api': 'http://localhost:5080' },
  },
  build: {
    // השרת מגיש את הלקוח מ-wwwroot
    outDir: '../server/wwwroot',
    emptyOutDir: true,
  },
})
