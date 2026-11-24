import { useEffect, useState } from 'react'
import { api, WORKSPACE_TR, type Me, type Ship, type Workspace } from './api'

const DEMO_PW = 'Deneme!123'
const DEMO_USERS = [
  { u: 'sirket', label: 'Şirket — Örnek Denizcilik A.Ş.' },
  { u: 'digersirket', label: 'Şirket — Diğer Denizcilik A.Ş.' },
  { u: 'dogrulayici', label: 'Doğrulayıcı — Örnek Doğrulama Kuruluşu' },
  { u: 'idare', label: 'Yetkili İdare' },
  { u: 'sistem', label: 'Sistem Yönetimi' },
]

export default function App() {
  const [me, setMe] = useState<Me | null>(null)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    api.me().then(setMe).finally(() => setLoading(false))
  }, [])

  if (loading) return <div className="container">Yükleniyor…</div>
  return me
    ? <Dashboard me={me} onLogout={async () => { await api.logout(); setMe(null) }} />
    : <Login onLogin={setMe} />
}

function Login({ onLogin }: { onLogin: (me: Me) => void }) {
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const submit = async (u: string, p: string) => {
    setBusy(true)
    setError(null)
    try {
      onLogin(await api.login(u, p))
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Giriş başarısız')
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <header className="topbar">
        <span className="brand">MRV-TR</span>
        <span className="spacer" />
        <span className="badge">Geliştirme sistemi</span>
      </header>
      <div className="container" style={{ maxWidth: 460 }}>
        <div className="card">
          <h2 style={{ marginTop: 0 }}>Giriş</h2>
          <form onSubmit={(e) => { e.preventDefault(); submit(username, password) }}>
            <div style={{ marginBottom: 12 }}>
              <label>Kullanıcı adı</label>
              <input value={username} onChange={(e) => setUsername(e.target.value)} autoFocus />
            </div>
            <div style={{ marginBottom: 12 }}>
              <label>Parola</label>
              <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} />
            </div>
            {error && <p style={{ color: '#c0392b', fontSize: 13 }}>{error}</p>}
            <button className="btn" disabled={busy} style={{ width: '100%' }}>{busy ? '…' : 'Giriş yap'}</button>
          </form>

          <hr style={{ border: 'none', borderTop: '1px solid var(--line)', margin: '18px 0' }} />
          <p style={{ fontSize: 13, color: 'var(--muted)', marginTop: 0 }}>
            Demo kullanıcıları (parola: <code>{DEMO_PW}</code>) — her biri farklı veri görür:
          </p>
          <div style={{ display: 'grid', gap: 6 }}>
            {DEMO_USERS.map((d) => (
              <button
                key={d.u}
                className="btn ghost"
                style={{ color: 'var(--btn)', borderColor: 'var(--line)', textAlign: 'left' }}
                disabled={busy}
                onClick={() => submit(d.u, DEMO_PW)}
              >
                {d.label}
              </button>
            ))}
          </div>
        </div>
      </div>
    </>
  )
}

// Her çalışma alanının gemi listesine bakışı farklıdır (rapor Böl.16.4/16.8, Tablo 41):
//  Şirket = kendi filosu · Doğrulayıcı = atanan gemiler · Yetkili idare = gözetim · Sistem = iş verisi görmez.
const WS_VIEW: Record<Workspace, { title: string; subtitle: string }> = {
  Sirket: {
    title: 'Filo',
    subtitle: 'Sorumluluğunuzdaki gemiler — sorumluluk dönemine göre süzülür.',
  },
  Dogrulayici: {
    title: 'Atanan gemiler',
    subtitle: 'Doğrulama için size atanan gemiler (gemi × dönem × rejim). Atama bitince erişim kalkar, geçmiş korunur.',
  },
  YetkiliIdare: {
    title: 'Gözetimdeki gemiler',
    subtitle: 'Yalnızca yetki alanınızda olan ve size RAPOR SUNULMUŞ gemileri görürsünüz (rapor Tablo 42). Rapor sunma akışı sonraki milestone\'da (M6) gelecek — şu an liste boş.',
  },
  SistemYonetimi: {
    title: 'Sistem yönetimi',
    subtitle: 'Bu çalışma alanı iş verisi içeriğini görmez (rapor YG-007).',
  },
}

function Dashboard({ me, onLogout }: { me: Me; onLogout: () => void }) {
  const [ships, setShips] = useState<Ship[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  const view = WS_VIEW[me.workspace]
  const isSystem = me.workspace === 'SistemYonetimi'

  useEffect(() => {
    if (isSystem) return // sistem yönetimi iş verisi çekmez
    api.ships().then((r) => setShips(r.ships)).catch((e) => setError(String(e)))
  }, [isSystem])

  return (
    <>
      <header className="topbar">
        <span className="brand">MRV-TR</span>
        <span className="ws-badge">{WORKSPACE_TR[me.workspace]}</span>
        <span
          className="decision-badge"
          title="Hangi kurumun hangi işlevsel role (çalışma alanına) atanacağı rapordaki açık kararlardan biridir (AK-02). Son eşleme kurumla netleşecek."
        >
          açık karar · AK-02
        </span>
        <span className="spacer" />
        <span className="who">
          {me.fullName ?? me.userName}
          <br />
          <span style={{ opacity: 0.8 }}>{me.organizationName}</span>
        </span>
        <button className="btn ghost" onClick={onLogout}>Çıkış</button>
      </header>

      <div className="container">
        <h2 style={{ marginBottom: 4 }}>{view.title}</h2>
        <p style={{ color: 'var(--muted)', marginTop: 0, fontSize: 13 }}>{view.subtitle}</p>

        {isSystem ? (
          <div className="card">
            <p style={{ marginTop: 0 }}>
              Sistem yönetimi; gemi, izleme planı ve emisyon raporu <b>içeriğini görmez</b> (rapor YG-007).
              İş verisi üzerinde değişiklik yapamaz, idari karar üretemez.
            </p>
            <p style={{ marginBottom: 0, color: 'var(--muted)' }}>
              Bu alanın yetkileri — kurum onayı, kullanıcı/rol yönetimi, kural ve emisyon katsayısı
              sürümleri, denetim izinin izlenmesi — sonraki milestone'larda eklenecek.
            </p>
          </div>
        ) : (
          <>
            {error && <p style={{ color: '#c0392b' }}>Hata: {error}</p>}
            {!ships && !error && <p>Yükleniyor…</p>}
            {ships && (
              <div className="card" style={{ padding: 0, overflow: 'hidden' }}>
                <table>
                  <thead>
                    <tr><th>IMO</th><th>Gemi</th><th>Tip</th><th>Bayrak</th></tr>
                  </thead>
                  <tbody>
                    {ships.length === 0 && (
                      <tr><td colSpan={4} style={{ color: 'var(--muted)' }}>Görüntülenecek gemi yok.</td></tr>
                    )}
                    {ships.map((s) => (
                      <tr key={s.id}>
                        <td>{s.imo}</td><td>{s.name}</td>
                        <td>{s.shipType ?? '—'}</td><td>{s.flag ?? '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </>
        )}

        <p style={{ fontSize: 12, color: '#9aabb3', marginTop: 24 }}>
          M1 — Kimlik + 4 çalışma alanı + sunucu-taraflı yetki (rapor Tablo 41/42, YG-006/060)
        </p>
      </div>
    </>
  )
}
