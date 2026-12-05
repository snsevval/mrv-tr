// @ts-nocheck
/*
 * Gerçek PDF çıktısı (yazdırma penceresi değil): jsPDF + jspdf-autotable, Türkçe karakterler için DejaVu Sans gömülür.
 * Kütüphane ve yazı tipleri yalnız PDF istendiğinde yüklenir (sayfa açılışını yavaşlatmaz).
 *
 *  pdfTable(title, head, body, filename)     — liste / tablo dışa aktarımı
 *  pdfFromHtml(html, { title, filename })   — belge olarak üretilmiş HTML (VR, DoC, rapor ve plan sürümleri)
 *  pdfFromElement(el, { title, filename })  — ekrandaki bölüm (gemi / şirket sayfası, tablo)
 *
 * HTML yapısı PDF bloklarına çevrilir: başlıklar, paragraflar, tablolar (birleşik hücreler dahil),
 * alan-değer ızgaraları (.kv / .kv3 / label + alan) ve imza blokları. Metin seçilebilir ve aranabilir kalır.
 */

import { t as tr, tJoined, currentLang } from './i18n.js'

let libPromise = null;
const toBase64 = buf => {
  const bytes = new Uint8Array(buf); let s = '';
  for (let i = 0; i < bytes.length; i += 0x8000) s += String.fromCharCode.apply(null, bytes.subarray(i, i + 0x8000));
  return btoa(s);
};
function loadLib() {
  libPromise ||= (async () => {
    const [jspdf, at, reg, bold] = await Promise.all([
      import('jspdf'), import('jspdf-autotable'),
      ...['/fonts/DejaVuSans.ttf', '/fonts/DejaVuSans-Bold.ttf'].map(u => fetch(u).then(r => {
        if (!r.ok) throw new Error('The PDF font could not be loaded.');
        return r.arrayBuffer();
      })),
    ]);
    return { jsPDF: jspdf.jsPDF || jspdf.default, autoTable: at.autoTable || at.default, reg: toBase64(reg), bold: toBase64(bold) };
  })();
  libPromise.catch(() => { libPromise = null; });
  return libPromise;
}

const M = 14;               // kenar boşluğu (mm)
const FONT = 'DejaVu';
const norm0 = s => String(s ?? '').replace(/[ \t\r\f\v ]+/g, ' ').replace(/ *\n */g, '\n').replace(/\n{3,}/g, '\n\n').trim();
// Türkçe arayüzde PDF de Türkçe: her satır sözlükten geçer; satırlara bölünmüş tek ifade (tablo başlığı) bütün olarak çevrilir
const norm = s => {
  const a = norm0(s), NL = String.fromCharCode(10);
  return (a.includes(NL) && tJoined(a)) || a.split(NL).map(x => tr(x)).join(NL);
};

function newDoc(L, orientation) {
  const doc = new L.jsPDF({ orientation, unit: 'mm', format: 'a4', compress: true });
  doc.addFileToVFS('DejaVuSans.ttf', L.reg); doc.addFont('DejaVuSans.ttf', FONT, 'normal');
  doc.addFileToVFS('DejaVuSans-Bold.ttf', L.bold); doc.addFont('DejaVuSans-Bold.ttf', FONT, 'bold');
  doc.setFont(FONT, 'normal');
  return doc;
}

/* ---------- HTML → bloklar ---------- */
const SKIP = new Set(['SCRIPT', 'STYLE', 'BUTTON', 'NAV', 'SELECT', 'TEMPLATE', 'svg', 'SVG', 'IMG', 'NOSCRIPT']);
const BLOCK = new Set(['DIV', 'P', 'TABLE', 'H1', 'H2', 'H3', 'H4', 'H5', 'H6', 'UL', 'OL', 'LI', 'SECTION', 'HEADER', 'FOOTER', 'FORM', 'FIELDSET', 'DL', 'DETAILS', 'ARTICLE']);

function controlValue(el) {
  if (el.tagName === 'SELECT') return el.selectedOptions?.[0]?.textContent || '';
  if (el.type === 'checkbox' || el.type === 'radio') return el.checked ? '☑' : '☐';
  return el.value ?? '';
}
// Satır içi metin: <br> → satır sonu, form alanları → değerleri
function inlineText(node, live) {
  if (node.nodeType === 3) return node.nodeValue;
  if (node.nodeType !== 1) return '';
  if (SKIP.has(node.tagName) && node.tagName !== 'SELECT') return '';
  if (live && isHidden(node)) return '';
  if (node.tagName === 'BR') return '\n';
  if (['INPUT', 'TEXTAREA', 'SELECT'].includes(node.tagName)) return node.type === 'hidden' ? '' : ` ${controlValue(node)} `;
  // yan yana öğeler (ör. <span>Ad</span><span>Tarih</span>) bitişik yazılmaz; alt / üst simge (CO₂) hariç
  let s = '', prevEl = false;
  for (const c of node.childNodes) {
    const t = inlineText(c, live), el = c.nodeType === 1 && !['SUB', 'SUP'].includes(c.tagName);
    if (prevEl && el && t && s && !/\s$/.test(s) && !/^\s/.test(t)) s += ' ';
    s += t; if (c.nodeType === 1 || t.trim()) prevEl = el;
  }
  return BLOCK.has(node.tagName) ? `\n${s}\n` : s;
}
function isHidden(el) {
  if (el.hidden || el.getAttribute?.('aria-hidden') === 'true') return true;
  if (!el.isConnected) return false;
  const cs = getComputedStyle(el);
  return cs.display === 'none' || cs.visibility === 'hidden';
}
function tableBlock(table, live) {
  const rows = [...table.rows].filter(r => !(live && isHidden(r)));
  const toCells = r => [...r.cells].filter(c => !(live && isHidden(c))).map(c => {
    const content = norm(inlineText(c, live));
    const cell = { content };
    if (c.colSpan > 1) cell.colSpan = c.colSpan;
    if (c.rowSpan > 1) cell.rowSpan = c.rowSpan;
    if (c.tagName === 'TH' || c.classList.contains('k')) cell.styles = { fontStyle: 'bold' };
    return cell;
  });
  const headRows = rows.filter(r => r.parentElement?.tagName === 'THEAD');
  const bodyRows = rows.filter(r => r.parentElement?.tagName !== 'THEAD');
  const head = headRows.map(toCells);
  const body = bodyRows.map(toCells).filter(r => r.length && r.some(c => c.content));
  // ilk sütun yalnız "Actions" düğmeleriyse PDF'e alınmaz
  const empties = (head[0] || []).length && head.every(r => !norm(r[0]?.content)) && body.every(r => !norm(r[0]?.content));
  if (empties) { head.forEach(r => r.shift()); body.forEach(r => r.shift()); }
  return (head.length || body.length) ? { table: { head, body, kv: !head.length && body.every(r => r.length === 2 && r[0].styles) } } : null;
}
function toBlocks(root, live) {
  const out = [];
  const pushText = (t, style) => { t = norm(t); if (t) out.push({ p: t, style }); };
  const walk = el => {
    for (const node of el.childNodes) {
      if (node.nodeType === 3) { pushText(node.nodeValue); continue; }
      if (node.nodeType !== 1) continue;
      if (SKIP.has(node.tagName) || (live && isHidden(node))) continue;
      if (node.matches('.tabs, .bar, .menu, .pager, .formbtns, .pagebtns, .no-pdf, .mb, .cfg-band-close')) continue;
      const tag = node.tagName;
      if (/^H[1-6]$/.test(tag) || node.matches('.wsec-title, .pub-title')) { const t = norm(node.textContent); if (t) out.push({ h: t, level: tag === 'H1' ? 1 : tag === 'H2' ? 2 : 3 }); continue; }
      if (tag === 'TABLE') { const b = tableBlock(node, live); if (b) out.push(b); continue; }
      // alan-değer ızgarası: <span class="k">Ad</span><span>Değer</span> …
      const kids = [...node.children];
      if (kids.length >= 2 && kids.some(k => k.classList.contains('k')) && kids.every(k => !BLOCK.has(k.tagName) || k.tagName === 'DIV')) {
        const pairs = [];
        for (let i = 0; i < kids.length; i++) {
          if (kids[i].classList.contains('k')) { pairs.push([norm(inlineText(kids[i], live)), norm(inlineText(kids[i + 1] || document.createElement('span'), live))]); i++; }
        }
        if (pairs.length) { out.push({ kv: pairs }); continue; }
      }
      // etiket + alan satırı (form): <label>Ad</label><div><input …></div>
      const label = kids.find(k => k.tagName === 'LABEL' && !k.querySelector('input[type=checkbox],input[type=radio]'));
      if (label && kids.length <= 4 && node.querySelector('input:not([type=hidden]),select,textarea')) {
        const v = norm(kids.filter(k => k !== label).map(k => inlineText(k, live)).join(' '));
        out.push({ kv: [[norm(label.textContent).replace(/\s*\*$/, ''), v]] }); continue;
      }
      if (node.matches('.sig')) { out.push({ sig: norm(inlineText(node, live)) }); continue; }
      if (tag === 'LI') { pushText('• ' + inlineText(node, live)); continue; }
      const hasBlock = kids.some(k => BLOCK.has(k.tagName) || k.matches?.('.k'));
      if (!hasBlock) { pushText(inlineText(node, live), tag === 'B' || tag === 'STRONG' ? 'bold' : undefined); continue; }
      walk(node);
    }
  };
  walk(root);
  // ardışık alan-değer satırlarını (iki sütunlu bloklar dahil) tek tabloda topla; boş satırlar atılır
  const merged = [];
  for (let b of out) {
    if (b.table?.kv) b = { kv: b.table.body.map(r => [r[0].content, r[1].content]) };
    if (b.kv) { b = { kv: b.kv.filter(([k, v]) => norm(k) || norm(v)) }; if (!b.kv.length) continue; }
    const last = merged[merged.length - 1];
    if (b.kv && last?.kv) last.kv.push(...b.kv); else merged.push(b.kv ? { kv: [...b.kv] } : b);
  }
  return merged;
}

/* ---------- bloklar → PDF ---------- */
function render(L, blocks, { title: title0 = 'MRV-TR', orientation = 'portrait' } = {}) {
  const title = tr(title0);
  const doc = newDoc(L, orientation);
  const W = doc.internal.pageSize.getWidth(), H = doc.internal.pageSize.getHeight();
  let y = M + 8;
  const ensure = need => { if (y + need > H - M - 6) { doc.addPage(); y = M + 8; } };
  const common = { theme: 'grid', margin: { left: M, right: M, top: M + 8, bottom: M + 4 }, styles: { font: FONT, fontSize: 8.5, cellPadding: 1.6, overflow: 'linebreak', lineColor: [170, 178, 186], lineWidth: 0.15, textColor: 20 },
    headStyles: { font: FONT, fontStyle: 'bold', fillColor: [228, 234, 238], textColor: 20 } };
  // belgenin kendi ana başlığı (h1) varsa büyük başlık tekrarlanmaz; sayfa üst bilgisinde yine yazar
  if (!blocks.some(b => b.h && b.level === 1)) {
    doc.setFontSize(14); doc.setFont(FONT, 'bold');
    for (const line of doc.splitTextToSize(title, W - 2 * M)) { doc.text(line, M, y); y += 6.5; }
    y += 1.5;
  }
  for (const b of blocks) {
    if (b.h) {
      ensure(10); y += b.level === 1 ? 3 : 2;
      doc.setFont(FONT, 'bold'); doc.setFontSize(b.level === 1 ? 13 : b.level === 2 ? 11 : 10);
      for (const line of doc.splitTextToSize(b.h, W - 2 * M)) { ensure(6); doc.text(line, M, y); y += 5.2; }
      y += 0.8;
    } else if (b.p || b.sig) {
      doc.setFont(FONT, b.style === 'bold' ? 'bold' : 'normal'); doc.setFontSize(9);
      if (b.sig) { ensure(22); y += 4; }
      for (const line of doc.splitTextToSize(b.p || b.sig, W - 2 * M)) { ensure(5); doc.text(line, M, y); y += 4.3; }
      if (b.sig) { doc.setDrawColor(120); doc.line(M, y + 6, M + 70, y + 6); y += 10; }
      y += 1.2;
    } else if (b.kv || b.table) {
      const kv = b.kv || (b.table.kv ? b.table.body.map(r => [r[0].content, r[1].content]) : null);
      if (kv) {
        L.autoTable(doc, { ...common, startY: y, body: kv.map(([k, v]) => [{ content: k, styles: { fontStyle: 'bold', fillColor: [244, 247, 249], cellWidth: Math.min(70, (W - 2 * M) * 0.38) } }, v]) });
      } else {
        L.autoTable(doc, { ...common, startY: y, head: b.table.head, body: b.table.body });
      }
      y = doc.lastAutoTable.finalY + 4;
    }
  }
  // üst / alt bilgi: belge adı, sayfa, üretim zamanı
  const pages = doc.getNumberOfPages(), stamp = new Date().toISOString().replace('T', ' ').slice(0, 16) + ' UTC';
  for (let i = 1; i <= pages; i++) {
    doc.setPage(i); doc.setFont(FONT, 'normal'); doc.setFontSize(7.5); doc.setTextColor(90);
    const trk = currentLang() === 'tr';
    doc.text('MRV-TR', M, M); doc.text(doc.splitTextToSize(title, W / 2)[0], W - M, M, { align: 'right' });
    doc.text(trk ? `Oluşturulma: ${stamp}` : `Generated ${stamp}`, M, H - M + 4);
    doc.text(trk ? `Sayfa ${i} / ${pages}` : `Page ${i} of ${pages}`, W - M, H - M + 4, { align: 'right' });
    doc.setTextColor(20);
  }
  return doc;
}

const safeName = n => String(n || 'document').replace(/[\\/:*?"<>|]+/g, '-').replace(/\.(pdf|html?)$/i, '') + '.pdf';
async function save(blocks, opts) {
  const L = await loadLib();
  const wide = opts.orientation || (blocks.some(b => b.table && Math.max(0, ...b.table.body.map(r => r.length), ...(b.table.head || []).map(r => r.length)) > 7) ? 'landscape' : 'portrait');
  render(L, blocks, { ...opts, orientation: wide }).save(safeName(opts.filename || opts.title));
}

export async function pdfTable(title, head, body, filename) {
  const cell = v => ({ content: norm(v) });
  await save([{ table: { head: [head.map(cell)], body: body.map(r => r.map(cell)) } }], { title, filename });
}
export async function pdfFromHtml(html, opts = {}) {
  const box = document.createElement('div');
  box.innerHTML = String(html).replace(/<script[\s\S]*?<\/script>/gi, '').replace(/<style[\s\S]*?<\/style>/gi, '').replace(/<title[\s\S]*?<\/title>/gi, '');
  await save(toBlocks(box, false), opts);
}
export async function pdfFromElement(el, opts = {}) {
  await save(toBlocks(el, true), opts);
}
