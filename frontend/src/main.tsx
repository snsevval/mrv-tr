import { createRoot } from 'react-dom/client'
import './index.css'
import './tema.css'
import './filom.css'
import App from './App.tsx'

// NOT: StrictMode yok — ported imperatif UI (thetis.boot) çift-mount'ta sıfırlanmasın diye.
createRoot(document.getElementById('root')!).render(<App />)
