import { useEffect } from 'react'
import { boot } from './legacy/thetis'
import { SHELL_HTML } from './legacy/shell'
import { startGuide } from './legacy/guide'
import { startI18n } from './legacy/i18n.js'
import { startPasswordEyes } from './legacy/password-eye'

/**
 * MRV-TR arayüzü: onaylı index.html (THETIS-MRV) UI'ı birebir React projesinde host edilir.
 * Kabuk markup'ı enjekte edilir, sonra ported uygulama (thetis.boot) başlatılır.
 * Sonraki adımlarda sahte rol anahtarı gerçek girişe, sahte veri gerçek API'ye bağlanır.
 */
export default function App() {
  useEffect(() => { startI18n(); boot(); startGuide(); startPasswordEyes() }, [])
  return <div dangerouslySetInnerHTML={{ __html: SHELL_HTML }} />
}
