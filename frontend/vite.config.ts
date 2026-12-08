import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// Geliştirmede React (5173) → '/api' çağrıları backend Web API'ye (5080) proxy'lenir.
// Böylece tarayıcı açısından aynı origin olur, CORS'a gerek kalmaz.
export default defineConfig({
  // MapLibre'nin yardımcı iş parçacığı (worker) ES modülü olarak paketlenir ve kendi sitemizden yüklenir
  worker: { format: 'es' },
  plugins: [react()],
  server: {
    port: 5173,
    // İnceleme için geçici Cloudflare tüneli (https://*.trycloudflare.com) üzerinden erişime izin ver
    allowedHosts: ['.trycloudflare.com', '.devtunnels.ms'],
    proxy: {
      '/api': {
        target: 'http://localhost:5080',
        changeOrigin: true,
      },
    },
  },
})
