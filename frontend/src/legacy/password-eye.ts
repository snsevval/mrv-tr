/**
 * Parola alanlarında göz düğmesi: basınca yazılan parola görünür, tekrar basınca gizlenir.
 * Sayfaya sonradan eklenen bütün parola alanlarına (giriş, etkinleştirme, parola sıfırlama / değiştirme,
 * kullanıcı ekleme / düzenleme) kendiliğinden eklenir. Düğme adı ekran okuyucu için de verilir.
 */
const EYE = '<svg viewBox="0 0 24 24" width="17" height="17" aria-hidden="true" focusable="false"><path fill="none" stroke="currentColor" stroke-width="1.8" d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3" fill="none" stroke="currentColor" stroke-width="1.8"/></svg>'
const EYE_OFF = '<svg viewBox="0 0 24 24" width="17" height="17" aria-hidden="true" focusable="false"><path fill="none" stroke="currentColor" stroke-width="1.8" d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3" fill="none" stroke="currentColor" stroke-width="1.8"/><path d="M4 20 20 4" stroke="currentColor" stroke-width="1.8"/></svg>'

function enhance(input: HTMLInputElement) {
  if (input.dataset.pwEye) return
  input.dataset.pwEye = '1'
  const wrap = document.createElement('span')
  wrap.className = 'pw-wrap'
  input.parentNode?.insertBefore(wrap, input)
  wrap.appendChild(input)
  const btn = document.createElement('button')
  btn.type = 'button'
  btn.className = 'pw-eye'
  const show = (visible: boolean) => {
    input.type = visible ? 'text' : 'password'
    btn.innerHTML = visible ? EYE_OFF : EYE
    btn.setAttribute('aria-label', visible ? 'Hide password' : 'Show password')
    btn.title = visible ? 'Hide password' : 'Show password'
    btn.setAttribute('aria-pressed', String(visible))
  }
  show(false)
  // odak alanda kalsın (imleç yeri değişmesin)
  btn.addEventListener('mousedown', e => e.preventDefault())
  btn.addEventListener('click', () => { show(input.type === 'password'); input.focus() })
  wrap.appendChild(btn)
}

export function startPasswordEyes() {
  const scan = (root: ParentNode) => root.querySelectorAll<HTMLInputElement>('input[type="password"]:not([data-pw-eye])').forEach(enhance)
  scan(document)
  new MutationObserver(list => {
    for (const m of list) for (const n of m.addedNodes) if (n.nodeType === 1) {
      const el = n as Element
      if (el.matches('input[type="password"]')) enhance(el as HTMLInputElement)
      else scan(el)
    }
  }).observe(document.body, { childList: true, subtree: true })
}
