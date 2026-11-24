import { useEffect } from 'react'
import { boot } from './legacy/thetis'
import { SHELL_HTML } from './legacy/shell'

/**
 * MRV-TR arayüzü: onaylı index.html (THETIS-MRV) UI'ı birebir React projesinde host edilir.
 * Kabuk markup'ı enjekte edilir, sonra ported uygulama (thetis.boot) başlatılır.
 * Sonraki adımlarda sahte rol anahtarı gerçek girişe, sahte veri gerçek API'ye bağlanır.
 */
export default function App() {
  useEffect(() => { boot() }, [])
  return <div dangerouslySetInnerHTML={{ __html: SHELL_HTML }} />
}
