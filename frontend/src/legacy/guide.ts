import { originalText, currentLang } from './i18n.js'
import { GUIDE_EN } from './guide-en'

// Rehber metinleri Türkçe yazılır (içindeki <b>düğme adları</b> İngilizce kalır, Türkçe ekranda sözlükle çevrilir).
// Dil İngilizceyken metnin İngilizcesi gösterilir (guide-en.ts); karşılığı yoksa Türkçesi kalır.
const L = (s: string) => (currentLang() === 'en' ? GUIDE_EN[s] ?? s : s)
// Rehber: sistemin içinde adım adım kullanım turu.
// Ekran karartılır, tıklanacak yer aydınlık kalır; yanında cam görünümlü bir kart ne yapılacağını
// numaralı adımlarla yazar. Kullanıcı kendisi tıklar, ekran değişince rehber kendiliğinden ilerler.
// Değer dayatmaz: ne seçileceğine kullanıcı karar verir, "Örnek göster" yalnız fikir verir.

type Ctx = Record<string, unknown>
// el: aydınlatılacak öğe · at: step.path içinde şu anki madde · note: ek açıklama · rect: el yerine özel alan
interface Hit { el: Element; at?: number; note?: string; rect?: () => DOMRect }
type Target = Hit | null
interface Step {
  title: string
  text: string
  path?: string[]
  example?: string
  find?: (c: Ctx) => Target
  done?: (c: Ctx) => boolean
  skip?: () => boolean
  next?: boolean
  // İleri yalnız bu true olunca açılır (adımdaki işlem yapılmadan geçilemesin)
  ready?: (c: Ctx) => boolean
}
interface Task { id: string; roles: string[]; title: string; desc: string; steps: Step[] }

/* ---------- küçük yardımcılar ---------- */
const visible = (el: Element | null | undefined): el is HTMLElement =>
  !!el && (el as HTMLElement).getClientRects().length > 0 && getComputedStyle(el).visibility !== 'hidden'
const topOverlay = (): Element | null => {
  const all = document.querySelectorAll('body > .overlay')
  return all.length ? all[all.length - 1] : null
}
// En üstteki pencere açıksa yalnız onun içinde arar (alttaki pencereler örtülüdür)
function q(css: string, text?: RegExp, scope?: Element | Document | null): HTMLElement | null {
  const root = scope ?? topOverlay() ?? document
  for (const el of root.querySelectorAll(css)) {
    if (!visible(el)) continue
    if (text && !text.test(originalText(el).trim())) continue
    return el
  }
  return null
}
const page = (css: string, text?: RegExp) => q(css, text, document)
const inDialog = (css: string) => { const o = topOverlay(); return o ? q(css, undefined, o) : null }
const dialogOpen = (css: string) => !!inDialog(css)
// sayfada (üstte başka pencere olsa bile) görünür mü
const present = (css: string) => [...document.querySelectorAll(css)].some(visible)
const dialogBox = (css: string): Element | null => inDialog(css)?.closest('.modal') ?? null
const menuItem = (go: string) => page(`body > .menu [data-go="${go}"]`)
const menuParent = (text: RegExp) => page('body > .menu > .item', text)
const hash = () => decodeURIComponent(location.hash)
const onShip = (tab?: string) => new RegExp(`^#private/myfleet/ship/[^/]+/edit/${tab ?? ''}`).test(hash())
const onMp = () => /^#private\/myfleet\/ship\/[^/]+\/(mrv|feu)-mp\//.test(hash())
const mpTab = (tab: string) => !!page(`#view .mp-tabs [data-tab="${tab}"].active`)
// Filo listesi (MY FLEET ana ekranı); başka sayfalardaki Actions menüleri sayılmaz
const onFleet = () => /^#private\/myfleet\/?$/.test(hash())
const onReport = () => /^#private\/ereports\/[^/]+/.test(hash())
const tableRows = () => [...document.querySelectorAll('#view tbody tr')].filter(r => visible(r) && !/No records found/i.test(originalText(r))).length
const dialogRows = () => { const o = topOverlay(); return o ? [...o.querySelectorAll('tbody tr')].filter(r => visible(r) && !/No records found/i.test(originalText(r))).length : 0 }
const pageText = () => originalText(document.querySelector('#view'))
const hit = (el: Element | null, at?: number, note?: string): Target => (el ? { el, at, note } : null)
// Ekle butonunun ait olduğu tablodaki dolu satır sayısı
function rowsNear(btn: Element | null): number {
  for (let el = btn?.parentElement; el && el.id !== 'view'; el = el.parentElement) {
    const body = el.querySelector('tbody')
    if (body) return [...body.querySelectorAll('tr')].filter(r => visible(r) && !r.classList.contains('empty') && !/No records found/i.test(originalText(r))).length
  }
  return 0
}
// Penceredeki alanların hepsi dolu mu (alan yoksa: hayır)
const filled = (ids: string[]) => ids.every(id => { const el = inDialog(id) as HTMLInputElement | null; return !!el && el.value.trim() !== '' })
// Sefer/liman penceresinin ilk sekmesi: tüm alanlar dolana kadar İleri kapalı, otomatik geçmez
const locationStep = (o: { title: string; text: string; example: string; path: string[]; first: string[]; all: string[] }): Step => ({
  title: o.title, text: o.text, example: o.example, path: o.path, next: true,
  find: c => {
    if (present(o.all[0]) && inDialog(o.all[0])) {
      c.ok = filled(o.all)
      return hit(dialogBox(o.all[0]), c.ok ? 2 : filled(o.first) ? 1 : 0)
    }
    if (c.ok) return hit(dialogBox('#vfSave'), 2)
    return hit(inDialog('[data-vt="voyage"]'), 0)
  },
  ready: c => !!c.ok,
})
const first = (...xs: Target[]): Target => xs.find(Boolean) ?? null
const isActive = (el: Element | null) => !!el && el.classList.contains('active')
// Filodaki Actions sütunu (tüm satırların Actions butonları birlikte aydınlanır)
function fleetActions(at: number): Target {
  if (!onFleet()) return null
  const firstBtn = page('#view .actbtn', /Actions/)
  if (!firstBtn) return null
  const table = firstBtn.closest('table') || document
  const rect = () => {
    const rs = [...table.querySelectorAll('.actbtn')].filter(visible).map(b => b.getBoundingClientRect())
    const l = Math.min(...rs.map(r => r.left)), tp = Math.min(...rs.map(r => r.top))
    return new DOMRect(l, tp, Math.max(...rs.map(r => r.right)) - l, Math.max(...rs.map(r => r.bottom)) - tp)
  }
  return { el: firstBtn, at, rect }
}
const navHit = (key: string, at: number) => hit(page(`#privNav a[data-nav="${key}"]`), at)

/* ---------- ortak adımlar ---------- */
const openShipStep: Step = {
  title: 'Gemi sayfasını aç',
  text: 'Tüm kayıtlar gemi sayfasından girilir.',
  path: ['Üst menüden <b>MY FLEET</b> butonuna tıkla.', 'Çalışacağın geminin satırındaki <b>Actions</b> butonuna tıkla.', 'Açılan menüde <b>Ship ›</b> üzerine gel.', 'Yanda açılan <b>Edit</b> butonuna tıkla.'],
  find: () => onFleet() ? first(hit(menuItem('ship-edit'), 3), hit(menuParent(/^Ship/), 2), fleetActions(1)) : navHit('myfleet', 0),
  done: () => onShip(),
}
const shipTabStep = (tab: string, label: string, text: string): Step => ({
  title: `${label} sekmesi`,
  text,
  path: [`Gemi sayfasında <b>${label}</b> sekmesine tıkla.`],
  find: () => hit(page(`#view [data-stab="${tab}"]`), 0),
  done: () => onShip(tab),
})
// "Ekle → pencereyi doldur → Save" adımı; birden çok satır eklenebilsin diye İleri ile geçilir
const addRowsStep = (o: { title: string; text: string; example?: string; add: () => HTMLElement | null; addLabel: string; dialog: string; fill: string }): Step => ({
  title: o.title,
  text: o.text,
  example: o.example,
  next: true,
  path: [`<b>${o.addLabel}</b> butonuna tıkla.`, o.fill, 'Başka satır ekleyeceksen aynı butona tekrar tıkla, bitince <b>İleri</b> butonuna bas.'],
  find: () => first(hit(dialogBox(o.dialog), 1), hit(o.add(), rowsNear(o.add()) ? 2 : 0)),
  ready: () => !present(o.dialog) && rowsNear(o.add()) > 0,
})
// Sefer/liman penceresindeki bir sekme: önce sekmeye tıklat, sonra alanları anlat
const vfTabStep = (tab: string, label: string, text: string, fill: string, input: string, example?: string): Step => ({
  title: label,
  text,
  example,
  next: true,
  path: [`Penceredeki <b>${label}</b> sekmesine tıkla.`, fill],
  find: c => {
    const btn = inDialog(`[data-vt="${tab}"]`)
    if (btn && !isActive(btn)) return hit(btn, 0)
    const el = inDialog(input) as HTMLInputElement | null
    if (el) c.filled = el.value.trim() !== ''
    return hit(dialogBox('#vfSave'), 1)
  },
  ready: c => !!c.filled,
})
const emissionRowsStep = (port: boolean): Step => ({
  title: 'Yakılan yakıtlar',
  text: port
    ? 'Limanda yakılan her yakıt için bir satır ekle. Emisyonu sistem kendisi hesaplar.'
    : 'Seferde yakılan her yakıt için bir satır ekle. Emisyonu sistem, yakıt miktarı ve emisyon faktöründen kendisi hesaplar.',
  example: port
    ? 'Gas oil (MGO) · Auxiliary engine · AE1 · 6 ton · Port activity: At berth'
    : '1. satır: HFO · Main engine · ME1 · 420 ton<br>2. satır: Gas oil (MGO) · Auxiliary engine · AE1 · 25 ton',
  next: true,
  path: [
    'Penceredeki <b>CO₂eq Emissions</b> sekmesine tıkla.',
    '<b>Add emissions</b> butonuna tıkla.',
    `<b>Fuel type</b>: gemide gerçekten yaktığın yakıtı seç (izleme planındaki yakıtlarla aynı olmalı). Kaynak türü, adı ve miktarı (ton) yaz${port ? ', <b>Port activity</b> seç' : ''}, sonra <b>Save</b>.`,
    'Başka yakıt varsa <b>Add emissions</b> butonuna tekrar tıkla, bitince <b>İleri</b> butonuna bas.',
  ],
  ready: c => !present('#emFuel') && Number(c.rows) > 0,
  find: c => {
    if (dialogOpen('#emFuel')) return hit(dialogBox('#emFuel'), 2)
    if (isActive(inDialog('[data-vt="co2"]'))) c.rows = dialogRows()
    const tab = inDialog('[data-vt="co2"]')
    if (tab && !isActive(tab)) return hit(tab, 0)
    return hit(inDialog('#vfAddEm'), dialogRows() ? 3 : 1)
  },
})
const saveRecordStep = (what: string): Step => ({
  title: 'Kaydet',
  text: `${what} kaydını kaydet. Pencere kapanınca kayıt tabloda görünür.`,
  path: ['Büyük pencerenin altındaki <b>Save</b> butonuna tıkla.'],
  find: () => hit(inDialog('#vfSave'), 0),
  done: () => !present('#vfSave'),
})
const resultStep = (text: string): Step => ({
  title: 'Sonuç', text, next: true,
  find: () => hit(page('#shipTab table') ?? page('#shipTab')),
})
const openReportStep = (go: string, verb: string): Step => ({
  title: 'Raporu aç',
  text: 'Emisyon raporuna filodan ulaşılır.',
  path: ['Üst menüden <b>MY FLEET</b> butonuna tıkla.', 'Geminin satırındaki <b>Actions</b> butonuna tıkla.', 'Açılan menüde <b>MRV Emission Report ›</b> üzerine gel.', `Yanda açılan <b>${verb}</b> butonuna tıkla.`],
  find: () => onFleet() ? first(hit(menuItem(go), 3), hit(menuParent(/^MRV Emission Report/), 2), fleetActions(1)) : navHit('myfleet', 0),
  done: () => onReport(),
})
const confirmTransition = (o: { title: string; text: string; trigger: string; label: string; ok: string; disabled: string }): Step => ({
  title: o.title,
  text: o.text,
  path: [`Üst sağdaki <b>${o.label}</b> butonuna tıkla.`, 'Açılan pencerede açıklamayı oku ve <b>Confirm</b> butonuna tıkla.'],
  find: c => {
    if (dialogOpen(o.ok)) { c.seen = true; return hit(inDialog(o.ok), 1) }
    const b = page(`#view [data-er-transition="${o.trigger}"]`) as HTMLButtonElement | null
    return hit(b, 0, b?.disabled ? o.disabled : undefined)
  },
  done: c => !!c.seen && !present(o.ok),
})
const navStep = (key: string, title: string, text: string): Step => ({
  title, text, next: true,
  find: () => hit(page(`#privNav a[data-nav="${key}"]`)),
  skip: () => !page(`#privNav a[data-nav="${key}"]`),
})
const summary = () => hit(page('#view .er-detail-summary'))

/* ---------- görevler ---------- */
const TASKS: Task[] = [
  {
    id: 'intro', roles: ['company', 'verifier', 'authority', 'flagstate', 'sysadmin'],
    title: 'Ekranı tanı', desc: 'Menüler ve ana bölümler',
    steps: [
      { title: 'Hoş geldin', text: 'Bu rehber sistemi kullanırken adım adım yol gösterir. Aydınlık kalan yere tıklarsın, rehber bir sonraki adıma kendisi geçer. İstediğin an kapatabilirsin.', next: true },
      { title: 'Ana menü', text: 'Üstteki menüden bölümler arasında geçersin. Gördüğün bölümler rolüne göre değişir.', next: true, find: () => hit(page('#privNav')) },
      { title: 'Mesaj panosu', text: 'Sistemden sana gelen mesajlar burada toplanır (ör. rapor doğrulandı, ek bilgi istendi, duyurular). <b>Open page</b> ilgili ekranı açar, <b>×</b> mesajı kapatır; kapattıkların <b>Alert history</b> bölümünde kalır.', next: true, find: () => hit(page('#view section.mb')) },
      navStep('myfleet', 'MY FLEET', 'Sorumlu olduğun gemiler. Her satırın <b>Actions</b> menüsünden gemiye, izleme planına ve emisyon raporuna ulaşırsın.'),
      navStep('mycompanies', 'MY COMPANIES', 'Şirket bilgilerin.'),
      navStep('oversight', 'OVERSIGHT', 'Sana sunulmuş raporlar ve izleme planları burada listelenir.'),
      navStep('accreditations', 'ACCREDITATIONS', 'Doğrulayıcı kuruluşların akreditasyonları.'),
      navStep('users', 'USERS', 'Bütün kullanıcı hesapları: askıya alma, yeniden etkinleştirme, kilit açma ve parola sıfırlama e-postası. Her işlem gerekçesiyle kayda geçer.'),
      navStep('announcements', 'ANNOUNCEMENTS', 'Kullanıcılara duyuru yayımla (ör. planlı bakım); seçtiğin kitlenin mesaj panosuna düşer.'),
      navStep('config', 'CONFIG', 'Şirket bilgileri, kullanıcılar ve bildirim ayarları.'),
      navStep('support', 'SUPPORT', 'Sık sorulan sorular.'),
      { title: 'Hesap', text: 'Sağ üstte kim olarak giriş yaptığın yazar. Çıkış butonu da burada.', next: true, find: () => hit(page('header .userbox')) },
      { title: 'Rehber her zaman burada', text: 'Bir işlemi yapmak istediğinde ekranın alt köşesindeki <b>Rehber</b> butonundan görevi seç.', next: true, find: () => hit(page('#gdBtn')) },
    ],
  },
  {
    id: 'mp', roles: ['company'],
    title: 'İzleme planı oluştur', desc: 'Ölçüm ekipmanı, yakıtlar ve emisyon kaynakları',
    steps: [
      openShipStep,
      {
        title: 'İzleme planını aç',
        text: 'İzleme planı, gemide emisyonun nasıl ölçüleceğini anlatır. Rapor bu plana dayanır.',
        path: ['Üst bardaki <b>Monitoring Plan ▾</b> butonuna tıkla.', '<b>MRV Monitoring Plan</b> seçeneğini seç.', 'Gemi için henüz plan yoksa sorulur: <b>Confirm</b> ile oluştur.'],
        find: () => first(hit(inDialog('#mpCreateYes'), 2), hit(menuItem('Mrv'), 1), hit(page('#view #mpMenu'), 0)),
        done: () => onMp(),
      },
      { title: 'Planın bölümleri', text: 'Plan sekmelerden oluşur. Rapor için şu üçü zorunlu ve bu sırayla doldurulur: <b>Measuring equipment</b>, <b>Fuel types and EF</b>, <b>Emission sources</b>.', next: true, find: () => hit(page('#view .mp-tabs')) },
      {
        title: 'Ölçüm ekipmanı', text: 'Yakıt tüketimini ölçen cihazlar.',
        path: ['<b>Measuring equipment</b> sekmesine tıkla.'],
        find: () => hit(page('#view [data-tab="measuring-equipment"]'), 0),
        done: () => mpTab('measuring-equipment'),
      },
      addRowsStep({
        title: 'Ekipman ekle', text: 'Gemideki her ölçüm cihazı için bir satır ekle.',
        example: 'Name: Flow meter ME · Applied to: Fuel line',
        add: () => page('#view [data-monitoring-add]'), addLabel: 'Add measurement equipment', dialog: '#eqName',
        fill: 'Açılan pencerede cihazın adını yaz, nereye uygulandığını seç ve <b>Save</b> butonuna bas.',
      }),
      {
        title: 'Yakıt türleri', text: 'Gemide kullanılan yakıtlar ve emisyon faktörleri.',
        path: ['<b>Fuel types and EF</b> sekmesine tıkla.'],
        find: () => hit(page('#view [data-tab="fuel-types"]'), 0),
        done: () => mpTab('fuel-types'),
      },
      addRowsStep({
        title: 'Yakıt ekle',
        text: 'Gemide kullandığın her yakıt için bir satır ekle. Factor reference olarak <b>Default</b> seçersen faktör standart değerle kendisi gelir.<br><b>Dikkat:</b> Buradaki yakıtlar, emisyon kaynaklarında seçeceğin yakıtlarla aynı olmalı, yoksa sistem hata verir.',
        example: 'Fossil fuel · Heavy fuel oil (HFO) · Default: 3.114<br>Fossil fuel · Gas oil (MGO) · Default: 3.206',
        add: () => page('#view #mpAddFuel'), addLabel: 'Add fuel type', dialog: '#ftType',
        fill: 'Açılan pencerede <b>Fuel origin</b>, <b>Fuel type</b> ve <b>Factor reference</b> seç, sonra <b>Save</b>.',
      }),
      {
        title: 'Emisyon kaynakları', text: 'Yakıt yakan makineler (ana makine, jeneratör, kazan).<br>Üstte "Fuel type(s) … not in line" hatası görüyorsan normal: kaynakları ekleyince kaybolur.',
        path: ['<b>Emission sources</b> sekmesine tıkla.'],
        find: () => hit(page('#view [data-tab="emission-sources"]'), 0),
        done: () => mpTab('emission-sources'),
      },
      addRowsStep({
        title: 'Kaynak ekle',
        text: 'Her makine için bir satır ekle: hangi yakıtı yaktığını, hangi yöntemle izlendiğini ve hangi ekipmanla ölçüldüğünü seç.',
        example: 'Main engine · ME1 · HFO · Method C · Flow meter ME · Default values · 2<br>Auxiliary engine · AE1 · MGO · Method C · Flow meter AE · Default values · 2',
        add: () => page('#view [data-monitoring-add]'), addLabel: 'Add CO₂ emission source', dialog: '#srcType',
        fill: 'Kaynak türü ve adını yaz. <b>Potential fuel types</b> listesinden yalnız Fuel types sekmesinde eklediklerini seç. Yöntemi ve ekipmanı seç, <b>Save</b>.',
      }),
      { title: 'Plan hazır', text: 'İzleme planı tamam. Sayfanın üstünde kırmızı bir hata varsa ilgili sekmeye dönüp düzelt.<br>Sıradaki görev: <b>Sefer emisyonu gir</b>.', next: true },
    ],
  },
  {
    id: 'voyage', roles: ['company'],
    title: 'Sefer emisyonu gir', desc: 'Nereden nereye, ne kadar yakıt',
    steps: [
      openShipStep,
      shipTabStep('voyage', 'Voyage emissions', 'Geminin her seferi ayrı bir kayıttır.'),
      {
        title: 'Yeni sefer', text: 'Yeni bir sefer kaydı aç.',
        path: ['<b>Add Voyage emission</b> butonuna tıkla.'],
        find: () => hit(page('#view #shipTab [data-sv="add"]'), 0),
        done: () => present('#vfDepC'),
      },
      locationStep({
        title: 'Kalkış ve varış',
        text: 'Sistem seferin AB kapsamında olup olmadığını limanlardan kendisi belirler.',
        example: 'Türkiye · Istanbul · 01-03-2025 08:00<br>Netherlands (EEA State) · Rotterdam · 09-03-2025 14:00',
        path: ['Kalkış ülkesi, limanı, tarihi ve saatini (ATD) gir.', 'Varış ülkesi, limanı, tarihi ve saatini (ATA) gir.', "Tüm alanlar doldu: <b>İleri</b> butonuna bas."],
        first: ['#vfDepC', '#vfDepP', '#vfAtdD', '#vfAtdT'],
        all: ['#vfDepC', '#vfDepP', '#vfAtdD', '#vfAtdT', '#vfArrC', '#vfArrP', '#vfAtaD', '#vfAtaT'],
      }),
      vfTabStep('sea', 'Time at sea', 'Denizde geçen süre (saat).', 'Normal seyir ve demirde bekleme saatlerini gir, sonra <b>İleri</b> butonuna bas.', '#vfSeaR', 'Regular navigation 192 · At anchorage 6'),
      vfTabStep('dist', 'Distance travelled', 'Kat edilen mesafe (deniz mili).', 'Mesafeyi gir, sonra <b>İleri</b> butonuna bas.', '#vfDistR', 'Regular navigation 3050 · On laden voyage 3050'),
      vfTabStep('cargo', 'Cargo and transport work', 'Taşınan yük (ton). Taşıma işi ve verimlilik bundan hesaplanır.', 'Yük miktarını gir, sonra <b>İleri</b> butonuna bas.', '#vfCargo', 'Cargo 18000'),
      emissionRowsStep(false),
      saveRecordStep('Sefer'),
      resultStep('Sefer tabloya eklendi. MRV, ETS ve DCS emisyonlarını sistem kendisi hesapladı.<br>Sıradaki görev: <b>Liman emisyonu gir</b>.'),
    ],
  },
  {
    id: 'port', roles: ['company'],
    title: 'Liman emisyonu gir', desc: 'Limanda beklerken yakılan yakıt',
    steps: [
      openShipStep,
      shipTabStep('port', 'Port emissions', 'Gemi limanda beklerken de yakıt yakar. Bu emisyon seferden ayrı girilir.'),
      {
        title: 'Yeni liman kaydı', text: 'Yeni bir liman kaydı aç.',
        path: ['<b>Add Port emission</b> butonuna tıkla.'],
        find: () => hit(page('#view #shipTab [data-sv="add"]'), 0),
        done: () => present('#vfArrC'),
      },
      locationStep({
        title: 'Liman ve tarihler', text: 'Hangi limanda, ne zaman vardı ve ne zaman ayrıldı.',
        example: 'Netherlands (EEA State) · Rotterdam · varış 09-03-2025 14:00 · ayrılış 11-03-2025 10:00',
        path: ['Ülke ve limanı gir.', 'Varış (ATA) ve ayrılış (ATD) tarihini ve saatini gir.', "Tüm alanlar doldu: <b>İleri</b> butonuna bas."],
        first: ['#vfArrC', '#vfArrP'],
        all: ['#vfArrC', '#vfArrP', '#vfAtaD', '#vfAtaT', '#vfAtdD', '#vfAtdT'],
      }),
      emissionRowsStep(true),
      saveRecordStep('Liman'),
      resultStep('Liman kaydı eklendi, emisyonu hesaplandı.<br>Sıradaki görev: <b>Yıllık emisyon oluştur</b>.'),
    ],
  },
  {
    id: 'annual', roles: ['company'],
    title: 'Yıllık emisyon oluştur', desc: 'Sefer ve liman kayıtlarının yıllık toplamı',
    steps: [
      openShipStep,
      shipTabStep('annual', 'Annual emissions', 'Yılın tüm sefer ve liman kayıtları burada tek bir yıllık toplamda birleşir. Rapor bu toplamdan oluşur.'),
      {
        title: 'Yeni yıllık kayıt', text: 'Yıllık kaydı aç.',
        path: ['<b>Add Annual emission</b> butonuna tıkla.'],
        find: () => hit(page('#view #addAnnualEmission'), 0),
        done: () => present('#afSave'),
      },
      {
        title: 'Dönem ve otomatik doldurma',
        text: '<b>Automatic data filling</b> o yılın sefer ve liman kayıtlarını toplar, elle girmen gerekmez.',
        example: 'Reporting period: 2025',
        path: ['<b>Reporting period</b> listesinden yılı seç.', '<b>Automatic data filling</b> butonuna tıkla.', 'Açılan pencerede <b>Confirm</b> butonuna tıkla.', 'Toplamlar doldu: <b>Save</b> butonuna tıkla.'],
        find: c => {
          if (dialogOpen('#afConfirm')) { c.auto = true; return hit(inDialog('#afConfirm'), 2) }
          const period = inDialog('#afPeriod') as HTMLSelectElement | null
          if (period && !period.value) return hit(period, 0)
          if (!c.auto) return hit(inDialog('#afAuto'), 1)
          return hit(inDialog('#afSave'), 3)
        },
        done: c => !!c.auto && !present('#afSave'),
      },
      resultStep('Yıllık toplam oluştu.<br>Sıradaki görev: <b>Emisyon raporu oluştur ve gönder</b>.'),
    ],
  },
  {
    id: 'report', roles: ['company'],
    title: 'Emisyon raporu oluştur ve gönder', desc: 'Raporu hazırla, doğrulayıcıya gönder',
    steps: [
      openShipStep,
      {
        title: 'Yeni rapor', text: 'Yıllık verilerden resmi emisyon raporu oluşturulur.',
        path: ['Üst bardaki <b>Emission Report ▾</b> butonuna tıkla.', 'Açılan menüde <b>MRV ›</b> üzerine gel.', 'Yanda açılan <b>Create</b> butonuna tıkla.'],
        find: () => first(hit(menuItem('create-report'), 2), hit(menuParent(/^MRV/), 1), hit(page('#view #erMenu'), 0)),
        done: () => present('#erParticularsPeriod') || onReport(),
      },
      {
        title: 'Raporlama dönemi', text: 'Bu yıl için yıllık emisyon kaydı olmalı.',
        example: 'Period: 2025',
        path: ['Dönemi seç ve <b>Save</b> butonuna bas.', 'Çıkan uyarıda <b>Confirm</b> butonuna tıkla.'],
        find: () => first(hit(inDialog('#erPeriodConfirm'), 1), hit(dialogBox('#erParticularsPeriod'), 0)),
        done: () => onReport(),
      },
      { title: 'Rapor taslak olarak açıldı', text: 'Rapor <b>Draft</b> durumunda. Sekmelerde raporun bölümleri var, toplamlar yıllık kayıttan geldi.', next: true, find: summary },
      {
        title: 'Ekipman ve kaynakları plandan al',
        text: 'Ölçüm ekipmanları ve emisyon kaynakları izleme planından tek tıkla gelir, tekrar girilmez.',
        next: true,
        path: ['<b>Measuring equipment</b> sekmesine tıkla.', '<b>Load table from MP</b> butonuna tıkla.', 'Açılan pencerede <b>Confirm</b> butonuna tıkla.', 'Tablolar plandan geldi: <b>İleri</b> butonuna bas.'],
        find: c => {
          const ok = dialogOpen('.modal-foot .btn') ? q('.modal-foot button', /^Confirm$/) : null
          if (ok) return hit(ok, 2)
          const tab = page('#view [data-er-tab="equipment"]')
          if (tab && !isActive(tab)) return hit(tab, 0)
          if (/Tables loaded from the monitoring plan/.test(pageText())) c.loaded = true
          if (tableRows()) c.loaded = true
          return hit(page('#view [data-monitoring-import]'), c.loaded ? 3 : 1)
        },
        ready: c => !!c.loaded,
      },
      confirmTransition({
        title: 'Doğrulayıcıya gönder',
        text: 'Rapor bağımsız doğrulayıcıya gider. Gönderildiği anda kilitlenir, şirket artık değiştiremez.',
        trigger: 'Gonder', label: 'Submit to Verifier', ok: '#erSubOk',
        disabled: 'Bu buton şu an kapalı: rapor zaten gönderilmiş ya da gemiye doğrulayıcı atanmamış.',
      }),
      { title: 'Gönderildi', text: 'Rapor <b>Submitted to Verifier</b> durumunda. Doğrulayıcı onayladığında <b>Raporu Yetkili İdareye sun</b> görevine geç.', next: true, find: summary },
    ],
  },
  {
    id: 'commission', roles: ['company'],
    title: 'Raporu Yetkili İdareye sun', desc: 'Doğrulanmış raporu yetkili idareye gönder',
    steps: [
      openReportStep('er-edit', 'Edit'),
      { title: 'Doğrulama sonucu', text: 'Rapor durumu <b>Verified as Satisfactory</b> olmalı. Değilse doğrulayıcının onayını bekle.', next: true, find: summary },
      confirmTransition({
        title: 'Yetkili İdareye sun',
        text: 'Doğrulanmış rapor Yetkili İdareye sunulur ve süreç tamamlanır.',
        trigger: 'IdareyeSun', label: 'Submit to Administering Authority', ok: '#erSubOk',
        disabled: 'Bu buton şu an kapalı: rapor henüz doğrulanmadı ya da zaten sunuldu.',
      }),
      { title: 'Tamamlandı', text: 'Rapor <b>Submitted to Administering Authority</b> durumunda. Yetkili idare raporu kendi ekranında görür.', next: true, find: summary },
    ],
  },
  {
    id: 'verify', roles: ['verifier'],
    title: 'Raporu doğrula', desc: 'Gelen raporu incele ve sonuçlandır',
    steps: [
      openReportStep('er-view', 'View'),
      { title: 'Raporu incele', text: 'Sekmeleri gez: gemi bilgileri, ölçüm ekipmanı, emisyon kaynakları ve toplamlar. Yalnız sana atanmış gemilerin raporlarını görürsün.', next: true, find: () => hit(page('#view #er-detail-tabs')) },
      {
        title: 'Sonuç ver',
        text: 'Üç seçeneğin var:<br><b>Verified as Satisfactory</b>: rapor uygun, onayla.<br><b>Submit to Company</b>: düzeltme iste, rapor şirkete döner.<br><b>Not Compliant</b>: rapor uygun değil.',
        path: ['Rapor uygunsa <b>Verified as Satisfactory</b> butonuna tıkla.', 'Açılan pencerede <b>Confirm</b> butonuna tıkla.'],
        find: c => {
          if (dialogOpen('#erVOk')) { c.seen = true; return hit(inDialog('#erVOk'), 1) }
          const b = page('#view [data-er-transition="Dogrula"]') as HTMLButtonElement | null
          return hit(b, 0, b?.disabled ? 'Butonlar kapalı: bu rapor şu an doğrulamada değil (henüz gönderilmemiş ya da zaten sonuçlanmış).' : undefined)
        },
        done: c => !!c.seen && !present('#erVOk'),
      },
      { title: 'Tamamlandı', text: 'Kararın kaydedildi. Onayladıysan şirket raporu artık Yetkili İdareye sunabilir.', next: true, find: summary },
    ],
  },
  {
    id: 'oversight', roles: ['authority'],
    title: 'Sunulan raporları incele', desc: 'Yetkili İdareye sunulmuş raporlar',
    steps: [
      { title: 'Denetim ekranı', text: 'Şirketlerin sunduğu raporlar burada listelenir. Yalnız sana sunulmuş raporları görürsün.', path: ['Üst menüden <b>OVERSIGHT</b> butonuna tıkla.'], find: () => navHit('oversight', 0), done: () => /^#private\/oversight/.test(hash()) },
      { title: 'Rapor listesi', text: 'Her satırda gemi, dönem ve raporun durumu yer alır (ör. <b>Submitted to Administering Authority</b>). Satırdaki <b>View</b> düğmesiyle raporu açarsın; ek bilgi isteme ve idari karar düğmeleri raporun sayfasındadır. Sana sunulan izleme planları da aynı ekranda listelenir.', next: true, find: () => hit(page('#view table')) },
    ],
  },
]

/* ---------- motor ---------- */
const KEY = 'mrvGuide'
let task: Task | null = null
let idx = 0
let dir = 1
let ctx: Ctx = {}
let lastSig = ''
let lastEl: Element | null = null
let showExample = false
let spot: HTMLDivElement, card: HTMLDivElement, btn: HTMLButtonElement, list: HTMLDivElement

const role = () => document.body.dataset.role || ''
// Giriş yapılmış alan: üst özel menü görünüyorsa (body sınıfına bağlı kalmadan)
const isPrivate = () => !!role() && visible(document.getElementById('privHeader'))
function save() { try { if (task) sessionStorage.setItem(KEY, JSON.stringify({ id: task.id, i: idx })); else sessionStorage.removeItem(KEY) } catch { /* yok */ } }

function start(tk: Task, i = 0) { task = tk; idx = i; dir = 1; ctx = {}; lastSig = ''; showExample = false; list.hidden = true; save(); tick() }
function stop() { task = null; save(); spot.hidden = true; card.hidden = true; lastEl = null }
function go(i: number) {
  if (!task) return
  if (i >= task.steps.length) return stop()
  dir = i < idx ? -1 : 1
  idx = Math.max(0, i); ctx = {}; lastSig = ''; showExample = false; save(); tick()
}

const PAD = 6
// Karartma katmanı: hedefin etrafı açık, geri kalan her yer karanlık (hedef yoksa tüm ekran karanlık)
function placeSpot(r: DOMRect | null) {
  spot.hidden = false
  spot.classList.toggle('none', !r)
  if (!r) { Object.assign(spot.style, { left: `${innerWidth / 2}px`, top: `${innerHeight / 2}px`, width: '0px', height: '0px' }); return }
  Object.assign(spot.style, { left: `${r.left - PAD}px`, top: `${r.top - PAD}px`, width: `${r.width + PAD * 2}px`, height: `${r.height + PAD * 2}px` })
}
// Kart hedefin yanına: sağ, sol, alt, üst sırasıyla sığan ve hedefi/açık menüyü örtmeyen ilk yer
function placeCard(r: DOMRect | null, el: Element | null) {
  const W = card.offsetWidth, H = card.offsetHeight, m = 16, gap = 18
  const fits = (x: number, y: number) => x >= m && y >= m && x + W <= innerWidth - m && y + H <= innerHeight - m
  let pos: [number, number] | null = null
  if (r) {
    // kaçınılacak alan: hedef + açık menüler (+ menüdeki alt menünün açılacağı yer)
    let L = r.left - PAD, T = r.top - PAD, R = r.right + PAD, B = r.bottom + PAD
    document.querySelectorAll('body > .menu').forEach(mn => {
      if (!visible(mn)) return
      const a = mn.getBoundingClientRect(); L = Math.min(L, a.left); T = Math.min(T, a.top); R = Math.max(R, a.right); B = Math.max(B, a.bottom)
    })
    if (el?.closest('body > .menu') && el.querySelector('.sub')) R += 170
    const clampY = (y: number) => Math.min(Math.max(y, m), innerHeight - H - m)
    const clampX = (x: number) => Math.min(Math.max(x, m), innerWidth - W - m)
    const cands: [number, number][] = [
      [R + gap, clampY(r.top)], [L - gap - W, clampY(r.top)],
      [clampX(r.left), B + gap], [clampX(r.left), T - gap - H],
    ]
    pos = cands.find(([x, y]) => fits(x, y)) ?? null
    if (!pos) {
      // sığmıyorsa köşelerden hedefle en az çakışanı
      const corners: [number, number][] = [[m, innerHeight - H - m], [innerWidth - W - m, innerHeight - H - m], [innerWidth - W - m, m + 90], [m, m + 90]]
      const overlap = ([x, y]: [number, number]) => Math.max(0, Math.min(x + W, R) - Math.max(x, L)) * Math.max(0, Math.min(y + H, B) - Math.max(y, T))
      pos = corners.reduce((a, b) => (overlap(b) < overlap(a) ? b : a))
    }
  } else pos = [(innerWidth - W) / 2, Math.max(m, (innerHeight - H) / 2)]
  card.style.left = `${Math.round(pos[0])}px`
  card.style.top = `${Math.round(pos[1])}px`
}

function renderCard(step: Step, target: Target, ready: boolean) {
  const n = task!.steps.length
  const at = target?.at
  const path = step.path ? `<ol class="gd-path">${step.path.map((p, i) => `<li class="${at === undefined ? '' : i < at ? 'done' : i === at ? 'now' : ''}"><span class="gd-num"></span><span>${L(p)}</span></li>`).join('')}</ol>` : ''
  const lost = step.find && !target && !step.next
    ? `<p class="gd-note">${L('Bu adımın ekranı şu an açık değil. <b>Geri</b> ile önceki adıma dönebilirsin.')}</p>` : ''
  card.innerHTML = `
    <div class="gd-top"><span>${L(task!.title)}</span><span class="gd-count">${idx + 1} / ${n}</span><button class="gd-x" data-g="close" aria-label="${L('Kapat')}"></button></div>
    <div class="gd-bar"><i style="width:${((idx + 1) / n) * 100}%"></i></div>
    <h4>${L(step.title)}</h4>
    <p class="gd-text">${L(step.text)}</p>
    ${path}${target?.note ? `<p class="gd-note">${L(target.note)}</p>` : ''}${lost}
    ${step.example ? `<button class="gd-link" data-g="ex">${L(showExample ? 'Örneği gizle' : 'Örnek göster')}</button>${showExample ? `<div class="gd-ex">${L(step.example)}<small>${L('Yalnız örnektir, kendi değerlerini gir.')}</small></div>` : ''}` : ''}
    <div class="gd-foot">
      <button class="gd-btn" data-g="back"${idx ? '' : ' disabled'}>${L('Geri')}</button>
      ${step.next || !step.find ? `<button class="gd-btn primary" data-g="next"${ready ? '' : ` disabled title="${L('Önce bu adımı tamamla')}"`}>${L(idx === n - 1 ? 'Bitir' : 'İleri')}</button>` : ''}
    </div>`
}

function tick() {
  // rehber öğeleri sayfadan düşmüşse geri ekle (buton hiç kaybolmasın)
  for (const el of [spot, card, list, btn]) if (!el.isConnected) document.body.append(el)
  btn.hidden = !isPrivate()
  if (!isPrivate()) { if (task) stop(); list.hidden = true; spot.hidden = true; return }
  if (!list.hidden) { placeSpot(null); return }
  if (!task) { spot.hidden = true; card.hidden = true; return }
  if (!task.roles.includes(role())) return stop()
  const step = task.steps[idx]
  if (step.skip && step.skip()) { if (idx + dir < 0) dir = 1; go(idx + dir); return }
  const target = step.find ? step.find(ctx) : null
  if (step.done && step.done(ctx)) { go(idx + 1); return }
  card.hidden = false
  const ready = !step.ready || step.ready(ctx)
  const sig = `${task.id}|${idx}|${target?.at}|${target?.note}|${!!target}|${showExample}|${ready}`
  if (sig !== lastSig) { renderCard(step, target, ready); lastSig = sig }
  const el = target?.el && visible(target.el) ? target.el : null
  const r = el ? (target!.rect ? target!.rect() : el.getBoundingClientRect()) : null
  if (el && el !== lastEl) {
    const b = el.getBoundingClientRect()
    if (b.bottom < 0 || b.top > innerHeight) el.scrollIntoView({ block: 'center', behavior: 'smooth' })
  }
  lastEl = el
  placeSpot(r)
  placeCard(r, el)
}

function openList() {
  const tasks = TASKS.filter(x => x.roles.includes(role()))
  list.innerHTML = `
    <div class="gd-top"><span>${L('Rehber')}</span><button class="gd-x" data-g="lclose" aria-label="${L('Kapat')}"></button></div>
    <h4>${L('Ne yapmak istiyorsun?')}</h4>
    <p class="gd-text">${L('Bir görev seç, adım adım göstereyim.')}${role() === 'company' ? L(' Sıra önemli: izleme planı, sefer, liman, yıllık, rapor.') : ''}</p>
    <button class="gd-more" data-g="more" aria-label="${L('Görevleri göster')}"><svg viewBox="0 0 24 24" width="22" height="22" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M6 9.5l6 6 6-6"/></svg></button>
    <ul class="gd-tasks" hidden>${tasks.map((x, i) => `<li class="${x.id === 'intro' || tasks.length < 3 ? 'wide' : ''}" style="--i:${i}"><button data-task="${x.id}"><span class="gd-tt"><b>${L(x.title)}</b><small>${L(x.desc)}</small></span></button></li>`).join('')}</ul>`
  list.hidden = false
  tick()
}

export function startGuide() {
  // önceki bir kopyadan (sayfa güncellemesi) kalan rehber öğelerini temizle
  const w = window as unknown as { __gdTimer?: number }
  if (w.__gdTimer) clearInterval(w.__gdTimer)
  for (const id of ['gdBtn', 'gdCard', 'gdList', 'gdSpot']) document.getElementById(id)?.remove()
  spot = Object.assign(document.createElement('div'), { id: 'gdSpot', hidden: true })
  card = Object.assign(document.createElement('div'), { id: 'gdCard', className: 'gd-glass', hidden: true })
  list = Object.assign(document.createElement('div'), { id: 'gdList', className: 'gd-glass', hidden: true })
  btn = Object.assign(document.createElement('button'), { id: 'gdBtn', hidden: true, type: 'button' })
  btn.innerHTML = `<span aria-hidden="true">?</span>${L('Rehber')}`
  // geliştirmede: İngilizcesi eksik rehber metni varsa konsola yaz (yeni metin eklenip çevirisi unutulmasın)
  if (import.meta.env.DEV) {
    const texts = TASKS.flatMap(t => [t.title, t.desc, ...t.steps.flatMap(st => [st.title, st.text, st.example ?? '', ...(st.path ?? [])])])
    const missing = [...new Set(texts.filter(x => x && !GUIDE_EN[x]))]
    if (missing.length) console.warn('Guide: missing English translations', missing)
  }
  document.body.append(spot, card, list, btn)

  // Rehberin kendi tıklamaları uygulamaya ulaşmasın (açık menüleri kapatmasın)
  for (const el of [card, list, btn]) for (const ev of ['click', 'mousedown', 'pointerdown']) el.addEventListener(ev, e => e.stopPropagation())

  btn.addEventListener('click', () => { if (!list.hidden) { list.hidden = true; tick(); return } stop(); openList() })
  list.addEventListener('click', e => {
    const el = (e.target as Element).closest('[data-task],[data-g]') as HTMLElement | null
    if (!el) return
    if (el.dataset.g === 'lclose') { list.hidden = true; tick(); return }
    // aşağı ok: görev kutularını aç
    if (el.dataset.g === 'more') { el.remove(); const ul = list.querySelector('.gd-tasks') as HTMLElement | null; if (ul) ul.hidden = false; return }
    const tk = TASKS.find(x => x.id === el.dataset.task)
    if (tk) start(tk)
  })
  card.addEventListener('click', e => {
    const g = ((e.target as Element).closest('[data-g]') as HTMLElement | null)?.dataset.g
    if (g === 'close') stop()
    else if (g === 'back') go(idx - 1)
    else if (g === 'next') { const st = task?.steps[idx]; if (!st?.ready || st.ready(ctx)) go(idx + 1) }
    else if (g === 'ex') { showExample = !showExample; tick() }
  })

  try {
    const saved = JSON.parse(sessionStorage.getItem(KEY) || 'null')
    const tk = saved && TASKS.find(x => x.id === saved.id)
    if (tk) { task = tk; idx = saved.i || 0 }
  } catch { /* yok */ }
  w.__gdTimer = window.setInterval(() => { try { tick() } catch { /* bir sonraki turda tekrar dener */ } }, 150)
  addEventListener('resize', tick)
  addEventListener('scroll', tick, true)
}
