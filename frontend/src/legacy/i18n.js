// @ts-nocheck
/*
 * Türkçe / İngilizce arayüz (spec: iki dilli arayüz, varsayılan Türkçe).
 *
 * Arayüz kodu İngilizce üretir (THETIS birebir); ekrana basılan metin sözlükle (i18n-tr.js) çevrilir:
 * metin düğümleri, placeholder / title / aria-label / alt, onay pencereleri ve sayfa başlığı. Dinamik metinler
 * (ör. "Displaying 1 - 5 of 5") kalıp kurallarıyla çevrilir. Her düğümün İngilizce aslı saklanır: kodun ve rehberin
 * ekrandaki metne bakan yerleri originalText() ile dilden bağımsız çalışır.
 * Kullanıcı verisi (ad, adres, gözlem) yalnız sözlükteki bir ifadeyle BİREBİR aynıysa değişir.
 */
import { TR, TR_PATTERNS } from './i18n-tr.js'

const KEY = 'mrvLang'
let lang = 'tr'
try { lang = localStorage.getItem(KEY) === 'en' ? 'en' : 'tr' } catch (e) { /* depolama yok */ }
export const currentLang = () => lang
export function setLang(l) {
  try { localStorage.setItem(KEY, l === 'en' ? 'en' : 'tr') } catch (e) { /* depolama yok */ }
  location.reload()
}

// eksik çeviri toplama (geliştirme): localStorage.mrvI18nCollect = '1'
let collect = false
try { collect = localStorage.getItem('mrvI18nCollect') === '1' } catch (e) { /* yok */ }
const reported = new Set()
const miss = s => {
  if (!collect || reported.has(s) || /[çğıöşüÇĞİÖŞÜ]/.test(s)) return
  reported.add(s); console.debug('I18N-MISS\t' + s)
}

const norm = s => s.replace(/\s+/g, ' ').trim()
const MAP = new Map(Object.entries(TR).map(([k, v]) => [norm(k), v]))
const OUT = new Set(MAP.values())
const UPPER = new Map([...MAP].filter(([k]) => /^[A-Za-z ]+$/.test(k)).map(([k, v]) => [k.toUpperCase(), v]))
const worth = s => /[A-Za-z]{2}/.test(s) && !/^[\w.+-]+@|^https?:|^#/.test(s)

function lookup(s) {
  const v = MAP.get(s)
  if (v !== undefined) return v
  // büyük harfle yazılmış etiket (menü adları): küçük harfli karşılığı bulunup Türkçe büyütülür
  if (s.length > 3 && s === s.toUpperCase() && /^[A-Z ]+$/.test(s)) {
    const u = UPPER.get(s)
    return u === undefined ? undefined : u.toLocaleUpperCase('tr')
  }
  for (const [re, fn] of TR_PATTERNS) {
    const m = s.match(re)
    if (m) return typeof fn === 'function' ? fn(...m.slice(1).map(x => x ?? ''), tx) : s.replace(re, fn)
  }
  // biçim ekleri: "Label *", "Label:", "Label ›", "Label…", "(Label)"
  const affix = s.match(/^(.*?)(\s*(?:\*|:|›|…|\.\.\.|↑|↓)+)$/)
  if (affix && affix[1]) { const v2 = MAP.get(affix[1].trim()); if (v2 !== undefined) return v2 + affix[2] }
  return undefined
}

// kalıp içindeki parçaları (alan adları, durumlar) çevirir; listeyse virgülle ayrılmış her öğe
function tx(part) {
  const s = norm(String(part ?? ''))
  if (!s) return s
  const v = lookup(s)
  if (v !== undefined) return v
  return s.includes(', ') ? s.split(', ').map(x => lookup(x) ?? x).join(', ') : s
}

/** Metni geçerli dile çevirir (İngilizcede ya da sözlükte yoksa olduğu gibi). */
export function t(text) {
  if (text == null) return text
  const raw = String(text)
  const s = norm(raw)
  if (!s || !worth(s)) return raw
  if (lang === 'en') { if (collect && !MAP.has(s) && lookup(s) === undefined) miss(s); return raw }
  const v = lookup(s)
  if (v === undefined && raw.trim().includes('\n')) {
    const lines = raw.split('\n')
    const out = lines.map(x => t(x))
    if (out.some((x, i) => x !== lines[i])) return out.join('\n')
  }
  if (v === undefined) { if (!OUT.has(s)) miss(s); return raw }
  const lead = raw.match(/^\s*/)[0], trail = raw.match(/\s*$/)[0]
  return lead + v + trail
}
const lower = s => norm(String(s ?? '')).toLocaleLowerCase(lang === 'tr' ? 'tr' : 'en')
/** Kullanıcının yazdığı metin, İngilizce adın kendisi ya da Türkçesi mi? (yazarak aranan alanlar) */
export const sameText = (original, typed) => norm(String(original)).toLowerCase() === norm(String(typed)).toLowerCase() || lower(t(original)) === lower(typed)
/** Yazılan Türkçe adı listedeki İngilizce asıl değerine çevirir; listede yoksa olduğu gibi bırakır. */
export const toOriginal = (typed, list) => list.find(x => sameText(x, typed)) ?? typed
/** Çok satırlı metin (onay pencereleri): her satır ayrı çevrilir. */
const tLines = s => String(s).split('\n').map(x => t(x)).join('\n')

/* ---------- DOM ---------- */
const ORIG = new WeakMap()       // metin düğümü → İngilizce aslı
const WROTE = new WeakMap()      // metin düğümü → son yazdığımız değer
const ATTRS = ['placeholder', 'title', 'aria-label', 'alt']
const SKIP_TAGS = new Set(['SCRIPT', 'STYLE', 'TEXTAREA', 'CODE', 'PRE', 'NOSCRIPT'])
const skip = el => !el || SKIP_TAGS.has(el.tagName) || el.closest?.('[data-no-i18n],[contenteditable="true"]')

/** <br> ile bölünmüş tek ifade ("Fuel or<br>Energy<br>Type"): sözlükte bütünü varsa parça parça değil bütün olarak çevrilir. */
export const tJoined = s => lang === 'tr' ? MAP.get(norm(String(s ?? ''))) : undefined
const JOIN_TAGS = new Set(['BR', 'SUB', 'SUP', 'SMALL'])
function doJoined(el) {
  if (lang !== 'tr' || !el.querySelector(':scope > br')) return false
  const kids = [...el.childNodes]
  if (!kids.every(n => n.nodeType === 3 || JOIN_TAGS.has(n.nodeName))) return false
  const orig = n => (WROTE.get(n) === n.nodeValue ? ORIG.get(n) : n.nodeValue) ?? ''
  const v = tJoined(kids.map(n => n.nodeType === 3 ? orig(n) : n.nodeName === 'BR' ? ' ' : n.textContent).join(''))
  if (v === undefined) return false
  let first = true
  for (const n of kids) {
    if (n.nodeType !== 3) { n.style.display = 'none'; continue }
    const o = orig(n), nv = first && o.trim() ? v : ''
    if (nv) first = false
    ORIG.set(n, o); WROTE.set(n, nv); n.nodeValue = nv
  }
  return true
}

function doText(node) {
  const el = node.parentElement
  if (skip(el)) return
  const cur = node.nodeValue
  if (WROTE.get(node) === cur) return
  if (doJoined(el)) return
  ORIG.set(node, cur)
  // "CO₂eq Emissions": alt simgeden sonra gelen ad tamlamanın parçasıdır
  const v = lang === 'tr' && node.previousSibling?.nodeName === 'SUB' && MAP.has('~' + norm(cur)) ? ' ' + MAP.get('~' + norm(cur)) + ' ' : t(cur)
  if (v !== cur) {
    // value özniteliği olmayan seçenekte değer görünen metindir: çeviri değeri (filtreleri) bozmasın
    if (el.tagName === 'OPTION' && !el.hasAttribute('value') && el.parentElement?.tagName !== 'DATALIST') el.setAttribute('value', el.value)
    WROTE.set(node, v); node.nodeValue = v
  } else WROTE.delete(node)
}
function doAttrs(el) {
  // yazı alanının içeriği (kullanıcının metni) çevrilmez, ama ipucu / başlık öznitelikleri çevrilir
  if (el?.tagName === 'TEXTAREA' ? el.closest('[data-no-i18n],[contenteditable="true"]') : skip(el)) return
  if (lang === 'tr' && el.getAttribute('lang') === 'en') el.setAttribute('lang', 'tr')   // büyük harf: i → İ
  for (const a of ATTRS) {
    if (!el.hasAttribute(a)) continue
    const cur = el.getAttribute(a), mark = `data-i18n-${a}`
    if (el.getAttribute(mark) === cur) continue
    const v = (a === 'placeholder' && lang === 'tr' && MAP.get('@' + norm(cur))) || t(cur)
    if (v !== cur) { el.setAttribute(mark, v); el.setAttribute(a, v) }
  }
  if (el.tagName === 'INPUT' && /^(button|submit|reset)$/.test(el.type) && el.value) {
    const v = t(el.value); if (v !== el.value) el.value = v
  }
}
function walk(root) {
  if (root.nodeType === 3) return doText(root)
  if (root.nodeType !== 1 || skip(root)) return
  doAttrs(root)
  const it = document.createTreeWalker(root, NodeFilter.SHOW_TEXT | NodeFilter.SHOW_ELEMENT)
  for (let n = it.nextNode(); n; n = it.nextNode()) {
    if (n.nodeType === 3) doText(n); else doAttrs(n)
  }
}

/** Öğenin İngilizce (asıl) metni — dilden bağımsız mantık ve rehber için. */
export function originalText(el) {
  if (!el) return ''
  if (el.nodeType === 3) return ORIG.get(el) ?? el.nodeValue
  let s = ''
  const it = document.createTreeWalker(el, NodeFilter.SHOW_TEXT)
  for (let n = it.nextNode(); n; n = it.nextNode()) s += (WROTE.get(n) === n.nodeValue ? ORIG.get(n) : n.nodeValue) ?? ''
  return s
}

let titleOrig = ''
function doTitle() {
  if (document.title !== t(titleOrig)) { titleOrig = document.title; const v = t(titleOrig); if (v !== titleOrig) document.title = v }
}

export function startI18n() {
  document.documentElement.lang = lang
  // sunucu e-postaları kullanıcının arayüz dilinde gönderir: her API isteğine dil başlığı eklenir
  const nativeFetch = window.fetch.bind(window)
  window.fetch = (input, init = {}) => {
    const url = typeof input === 'string' ? input : input?.url || ''
    if (!/^\/api\//.test(url)) return nativeFetch(input, init)
    const headers = new Headers(init.headers || (typeof input === 'string' ? undefined : input.headers))
    headers.set('X-Mrv-Lang', lang)
    return nativeFetch(input, { ...init, headers })
  }
  if (lang === 'tr' || collect) {
    walk(document.body)
    new MutationObserver(list => {
      for (const m of list) {
        if (m.type === 'characterData') doText(m.target)
        else if (m.type === 'attributes') doAttrs(m.target)
        else m.addedNodes.forEach(walk)
      }
    }).observe(document.body, { subtree: true, childList: true, characterData: true, attributes: true, attributeFilter: ATTRS })
    const _confirm = window.confirm.bind(window), _alert = window.alert.bind(window)
    window.confirm = msg => _confirm(tLines(msg))
    window.alert = msg => _alert(tLines(msg))
    titleOrig = document.title; doTitle()
    new MutationObserver(doTitle).observe(document.querySelector('title') || document.head, { childList: true, subtree: true, characterData: true })
  }
  // dil seçici (üst menü)
  const sw = () => `<div class="lang-sw" data-no-i18n role="group" aria-label="Language / Dil">
      <button type="button" data-lang="tr" class="${lang === 'tr' ? 'on' : ''}" lang="tr" title="Türkçe">TR</button>
      <button type="button" data-lang="en" class="${lang === 'en' ? 'on' : ''}" lang="en" title="English">EN</button></div>`
  document.querySelectorAll('header.top .userbox').forEach(box => { if (!box.querySelector('.lang-sw')) box.insertAdjacentHTML('afterbegin', sw()) })
  document.addEventListener('click', e => {
    const b = e.target.closest?.('.lang-sw [data-lang]')
    if (b && b.dataset.lang !== lang) setLang(b.dataset.lang)
  })
}
