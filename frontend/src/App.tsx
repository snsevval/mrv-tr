import { useEffect, useState, type ReactNode } from 'react'
import { api, WORKSPACE_TR, type Me, type Workspace, type FleetShip, type Ship } from './api'

/* ===== Navigasyon — index.html NAV_SVG / NAV_LABEL / ROLES birebir ===== */
const ICON: Record<string, ReactNode> = {
  myfleet: <svg viewBox="0 0 24 24"><path fill="currentColor" stroke="none" d="M2 14h20l-3 5H5zM6 13l1.6-3.5h8.2L18 13zM9.5 9V6.5h3V9z" /></svg>,
  mycompanies: <svg viewBox="0 0 24 24"><rect x="3" y="5" width="18" height="14" rx="1" /><path d="M3 10h18M3 14.5h18M8 10v9" /></svg>,
  config: <svg viewBox="0 0 24 24"><path d="M4 20l9-9M15 4l5 5-3 1-3-3zM4 4l16 16M4 4h3v3" /></svg>,
  support: <svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="9" /><path d="M12 11v6M12 7.5v.5" /></svg>,
  verifier: <svg viewBox="0 0 24 24"><path d="M12 3l7 3v5c0 4.6-3 7.8-7 9-4-1.2-7-4.4-7-9V6z" /><path d="M8.5 12l2.2 2.2L15.5 9.5" /></svg>,
  verification: <svg viewBox="0 0 24 24"><path d="M12 3l7 3v5c0 4.6-3 7.8-7 9-4-1.2-7-4.4-7-9V6z" /><path d="M8.5 12l2.2 2.2L15.5 9.5" /></svg>,
  oversight: <svg viewBox="0 0 24 24"><path d="M2 12s3.5-6 10-6 10 6 10 6-3.5 6-10 6-10-6-10-6z" /><circle cx="12" cy="12" r="3" /></svg>,
  calculator: <svg viewBox="0 0 24 24"><rect x="5" y="3" width="14" height="18" rx="1" /><path d="M8 7h8M8 11h2M12 11h4M8 15h2M12 15h4" /></svg>,
  quality: <svg viewBox="0 0 24 24"><path d="M12 3l7 3v5c0 4.6-3 7.8-7 9-4-1.2-7-4.4-7-9V6z" /><path d="M8.7 12l2.2 2.2 4.4-4.6" /></svg>,
  systemadmin: <svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="3" /><path d="M19.4 13a7.9 7.9 0 0 0 0-2l2-1.5-2-3.4-2.3 1a8 8 0 0 0-1.7-1l-.4-2.6H9l-.3 2.6a8 8 0 0 0-1.7 1l-2.4-1-2 3.4L4.6 11a7.9 7.9 0 0 0 0 2l-2 1.5 2 3.4 2.4-1a8 8 0 0 0 1.7 1l.3 2.6h4l.4-2.6a8 8 0 0 0 1.7-1l2.3 1 2-3.4z" /></svg>,
}
const LABEL: Record<string, string> = {
  myfleet: 'My Fleet', mycompanies: 'My Companies', config: 'Config', support: 'Support',
  verifier: 'Verifier', verification: 'Verification', oversight: 'Oversight',
  calculator: 'Calculator', quality: 'Data Quality', systemadmin: 'System Admin',
}
const WS_NAV: Record<Workspace, { items: string[]; home: string }> = {
  Sirket: { items: ['myfleet', 'mycompanies', 'config', 'support', 'verifier', 'calculator', 'quality'], home: 'myfleet' },
  Dogrulayici: { items: ['verification', 'support'], home: 'verification' },
  YetkiliIdare: { items: ['oversight', 'config', 'support'], home: 'oversight' },
  SistemYonetimi: { items: ['systemadmin', 'support'], home: 'systemadmin' },
}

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

  useEffect(() => { api.me().then(setMe).finally(() => setLoading(false)) }, [])

  if (loading) return <div style={{ padding: 24 }}>Yükleniyor…</div>
  return me
    ? <Shell me={me} onLogout={async () => { await api.logout(); setMe(null) }} />
    : <Login onLogin={setMe} />
}

/* ===================== Giriş ===================== */
function Login({ onLogin }: { onLogin: (me: Me) => void }) {
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const submit = async (u: string, p: string) => {
    setBusy(true); setError(null)
    try { onLogin(await api.login(u, p)) }
    catch (e) { setError(e instanceof Error ? e.message : 'Giriş başarısız') }
    finally { setBusy(false) }
  }

  return (
    <>
      <header className="top" id="pubHeader">
        <div className="logo"><span className="mark" /><b>MRV</b>-TR</div>
        <div className="userbox" />
      </header>
      <main id="view">
        <div style={{ maxWidth: 420, margin: '48px auto', padding: '0 16px' }}>
          <div style={{ background: '#fff', border: '1px solid var(--input-border)', padding: 24 }}>
            <h2 style={{ margin: '0 0 16px', color: 'var(--hdr)', fontWeight: 600 }}>Giriş</h2>
            <form onSubmit={(e) => { e.preventDefault(); submit(username, password) }}>
              <label style={lbl}>Kullanıcı adı</label>
              <input style={inp} value={username} onChange={(e) => setUsername(e.target.value)} autoFocus />
              <label style={lbl}>Parola</label>
              <input style={inp} type="password" value={password} onChange={(e) => setPassword(e.target.value)} />
              {error && <p style={{ color: '#b13a60', fontSize: 12.5 }}>{error}</p>}
              <button className="btn wide" disabled={busy} style={{ width: '100%', marginTop: 6 }}>{busy ? '…' : 'Giriş yap'}</button>
            </form>
            <div style={{ marginTop: 18, borderTop: '1px solid var(--row-line)', paddingTop: 14 }}>
              <div style={{ fontSize: 12, color: 'var(--muted)', marginBottom: 8 }}>Demo kullanıcıları (parola: {DEMO_PW})</div>
              <div style={{ display: 'grid', gap: 5 }}>
                {DEMO_USERS.map((d) => (
                  <button key={d.u} className="btn dark" disabled={busy}
                    style={{ textAlign: 'left', fontSize: 12.5 }} onClick={() => submit(d.u, DEMO_PW)}>
                    {d.label}
                  </button>
                ))}
              </div>
            </div>
          </div>
        </div>
      </main>
    </>
  )
}
const lbl: React.CSSProperties = { display: 'block', fontSize: 12.5, color: 'var(--label)', margin: '10px 0 3px' }
const inp: React.CSSProperties = { width: '100%', height: 30, padding: '4px 8px', border: '1px solid var(--input-border)' }

/* ===================== Özel kabuk (başlık + nav + ekran) ===================== */
function Shell({ me, onLogout }: { me: Me; onLogout: () => void }) {
  const nav = WS_NAV[me.workspace]
  const [active, setActive] = useState(nav.home)

  return (
    <>
      <header className="top" id="privHeader">
        <button className="navtoggle" aria-label="Main menu"><span /></button>
        <div className="logo"><span className="mark" /><b>MRV</b>-TR</div>
        <nav className="main" id="privNav">
          {nav.items.map((k) => (
            <a key={k} href={`#private/${k}`} data-nav={k} className={k === active ? 'active' : ''}
              onClick={(e) => { e.preventDefault(); setActive(k) }}>
              {ICON[k]}{LABEL[k]}
            </a>
          ))}
        </nav>
        <div className="userbox">
          <div className="welcome">
            <b>Welcome {me.organizationName}</b>
            <small>{WORKSPACE_TR[me.workspace]}</small>
          </div>
          <button className="hbtn" onClick={onLogout} aria-label="Logout">
            <span className="lbl">Logout</span>
            <svg viewBox="0 0 24 24"><path d="M10 4H4v16h6M9 12h11M16 8l4 4-4 4" /></svg>
          </button>
        </div>
      </header>

      <main id="view">
        <Screen me={me} active={active} />
      </main>
    </>
  )
}

function Screen({ me, active }: { me: Me; active: string }) {
  if (active === 'myfleet') return <MyFleet companyName={me.organizationName ?? ''} />
  if (active === 'verification') return <AssignedShips title="Verification — assigned ships"
    subtitle="Kuruluşunuza değerlendirme/doğrulama için atanan gemiler. Şirket verisine salt-okunur erişiminiz vardır." />
  if (active === 'oversight') return <AssignedShips title="Oversight"
    subtitle="Yalnızca yetki alanınızda olan ve size rapor sunulmuş gemiler görünür (rapor Tablo 42). Rapor sunma akışı M6'da gelecek." />
  if (active === 'systemadmin') return (
    <section className="wsec" style={pad}>
      <h2 className="wsec-title">System Admin</h2>
      <p className="role-note">Sistem yönetimi; gemi, izleme planı ve emisyon raporu içeriğini görmez (rapor YG-007).
        Yetkileri — kurum onayı, kullanıcı/rol yönetimi, kural ve emisyon katsayısı sürümleri, denetim izi — sonraki milestone'larda eklenecek.</p>
    </section>
  )
  return (
    <section className="wsec" style={pad}>
      <h2 className="wsec-title">{LABEL[active]}</h2>
      <p className="role-note">Bu ekran sonraki milestone'larda rapordaki tasarıma göre eklenecek.</p>
    </section>
  )
}
const pad: React.CSSProperties = { margin: '14px 13px' }

/* ===================== My Fleet (şirket) — index.html g-myfleet grid'i ===================== */
function MyFleet({ companyName }: { companyName: string }) {
  const [ships, setShips] = useState<FleetShip[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  const load = () => api.fleet().then((r) => setShips(r.ships)).catch((e) => setError(String(e.message ?? e)))
  useEffect(() => { load() }, [])

  return (
    <>
      <div className="tablewrap" style={{ margin: '14px 10px 0 13px' }}>
        <table className="grid rtable g-myfleet">
          <colgroup>
            <col className="c-act" /><col className="c-imo" /><col className="c-alert" /><col className="c-name" />
            <col className="c-flag" /><col className="c-type" /><col className="c-mp" /><col className="c-report" />
            <col className="c-vr" /><col className="c-period" /><col className="c-verifier" /><col className="c-companyName" />
          </colgroup>
          <thead>
            <tr>
              <th className="nosort" />
              <th>IMO</th><th>Alert</th><th>Name</th><th>Flag</th><th>Ship Type</th>
              <th>MP Status</th><th>Report Status</th><th>VR Status</th><th>Reporting Period</th>
              <th>Verifier</th><th>Company</th>
            </tr>
          </thead>
          <tbody>
            {error && <tr className="empty"><td colSpan={12} className="none">Hata: {error}</td></tr>}
            {!ships && !error && <tr className="empty"><td colSpan={12} className="none">Yükleniyor…</td></tr>}
            {ships && ships.length === 0 && <tr className="empty"><td colSpan={12} className="none">No records found!</td></tr>}
            {ships && ships.map((s) => (
              <tr key={s.id}>
                <td className="act"><button className="actbtn split" onClick={() => toast('Satır işlemleri (ata/bırak) sonraki adımda bağlanacak')}>Actions<i /></button></td>
                <td>{s.imo}</td>
                <td />
                <td className="l">{s.name}</td>
                <td>{s.flag ?? ''}</td>
                <td>{s.shipType ?? ''}</td>
                <td /><td /><td /><td />
                <td className="l">{s.assignments.map((a) => `${a.verifierName} (${a.regime})`).join(', ')}</td>
                <td className="l">{companyName}</td>
              </tr>
            ))}
          </tbody>
        </table>
        <div className="pager">
          <span className="right">{ships ? (ships.length ? `Displaying 1 - ${ships.length} of ${ships.length}` : 'No data to display') : ''}</span>
        </div>
      </div>
      <div className="pagebtns" style={{ margin: '0 10px 24px 13px' }}>
        <button className="btn" onClick={() => toast('Add Ship — sonraki adımda bağlanacak')}>Add Ship</button>
        <span>
          <button className="btn" onClick={() => toast('Download data in bulk')}>Download data in bulk</button>
          <button className="btn" onClick={() => toast('Upload data in bulk')}>Upload data in bulk</button>
        </span>
      </div>
    </>
  )
}

/* ===================== Doğrulayıcı / İdare — atanan/gözetim gemileri ===================== */
function AssignedShips({ title, subtitle }: { title: string; subtitle: string }) {
  const [ships, setShips] = useState<Ship[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => { api.ships().then((r) => setShips(r.ships)).catch((e) => setError(String(e.message ?? e))) }, [])

  return (
    <section className="wsec" style={pad}>
      <h2 className="wsec-title" style={{ marginTop: 6 }}>{title}</h2>
      <p className="wsec-sub">{subtitle}</p>
      <div className="tablewrap">
        <table className="grid rtable">
          <thead>
            <tr><th className="l">IMO</th><th className="l">Name</th><th className="l">Ship Type</th><th className="l">Flag</th></tr>
          </thead>
          <tbody>
            {error && <tr><td colSpan={4} className="none">Hata: {error}</td></tr>}
            {!ships && !error && <tr><td colSpan={4} className="none">Yükleniyor…</td></tr>}
            {ships && ships.length === 0 && <tr><td colSpan={4} className="none">No records found!</td></tr>}
            {ships && ships.map((s) => (
              <tr key={s.id}><td className="l">{s.imo}</td><td className="l">{s.name}</td><td className="l">{s.shipType ?? ''}</td><td className="l">{s.flag ?? ''}</td></tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  )
}

/* ===================== Küçük toast ===================== */
let toastTimer: number | undefined
function toast(msg: string) {
  let el = document.getElementById('toast')
  if (!el) { el = document.createElement('div'); el.id = 'toast'; el.className = 'toast'; document.body.appendChild(el) }
  el.textContent = msg
  el.classList.add('show')
  window.clearTimeout(toastTimer)
  toastTimer = window.setTimeout(() => el!.classList.remove('show'), 2200)
}
