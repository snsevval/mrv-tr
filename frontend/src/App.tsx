import { useEffect, useState } from 'react'

type Health = { status: string; app: string; framework: string; timeUtc: string }

export default function App() {
  const [health, setHealth] = useState<Health | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    fetch('/api/health')
      .then((r) => (r.ok ? r.json() : Promise.reject(new Error('HTTP ' + r.status))))
      .then(setHealth)
      .catch((e) => setError(String(e)))
  }, [])

  return (
    <main style={{ fontFamily: 'system-ui, sans-serif', textAlign: 'center', padding: '3rem 1rem' }}>
      <h1 style={{ marginBottom: 4 }}>MRV-TR</h1>
      <p style={{ color: '#55707c', marginTop: 0 }}>
        Gemi Kaynaklı Sera Gazı Emisyonları — İzleme · Raporlama · Doğrulama
      </p>
      <p>
        <span style={{ background: '#ffe08a', color: '#6b4e00', padding: '2px 10px', borderRadius: 6, fontSize: 13 }}>
          Geliştirme — resmî/yetkilendirilmiş sistem değildir
        </span>
      </p>

      <hr style={{ width: '40%', margin: '2rem auto', border: 'none', borderTop: '1px solid #d6dee2' }} />

      {error && <p style={{ color: '#c0392b' }}>⚠ Backend API'ye bağlanılamadı: {error}</p>}
      {!error && !health && <p style={{ color: '#55707c' }}>API kontrol ediliyor…</p>}
      {health && (
        <div style={{ color: '#2e7d32' }}>
          <p style={{ fontWeight: 600, margin: 0 }}>✓ Backend API bağlı</p>
          <p style={{ fontSize: 13, color: '#55707c' }}>
            {health.app} · .NET {health.framework} · {new Date(health.timeUtc).toLocaleString('tr-TR')}
          </p>
        </div>
      )}

      <p style={{ fontSize: 12, color: '#9aabb3', marginTop: 40 }}>
        M0 — React (Vite) ↔ ASP.NET Core Web API ↔ PostgreSQL
      </p>
    </main>
  )
}
