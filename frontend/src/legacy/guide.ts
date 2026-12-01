// Rehber: sistemin içinde adım adım kullanım turu.
// Ekrandaki gerçek butonu halkayla gösterir, yanında kısa açıklama verir; kullanıcı kendisi tıklar,
// ekran durumu değişince (sekme açıldı, pencere kapandı, sayfa değişti) bir sonraki adıma geçer.
// Değer dayatmaz: ne seçileceğine kullanıcı karar verir, "Örnek göster" yalnız fikir verir.

type Ctx = Record<string, unknown>
type Target = [Element, string] | null
interface Step {
  title: string
  text: string
  example?: string
  find?: (c: Ctx) => Target
  done?: (c: Ctx) => boolean
  skip?: () => boolean
  next?: boolean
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
    if (text && !text.test((el.textContent || '').trim())) continue
    return el
  }
  return null
}
const inDialog = (css: string) => { const o = topOverlay(); return o ? q(css, undefined, o) : null }
const dialogOpen = (css: string) => !!inDialog(css)
// sayfada (herhangi bir pencerede, üstte başka pencere olsa bile) var mı
const present = (css: string) => [...document.querySelectorAll(css)].some(visible)
const dialogBox = (css: string): Element | null => inDialog(css)?.closest('.modal') ?? null
const menuItem = (go: string) => q(`body > .menu [data-go="${go}"]`, undefined, document)
const menuParent = (text: RegExp) => q('body > .menu > .item', text, document)
const hash = () => decodeURIComponent(location.hash)
const onShip = (tab?: string) => new RegExp(`^#private/myfleet/ship/[^/]+/edit/${tab ?? ''}`).test(hash())
const onMp = () => /^#private\/myfleet\/ship\/[^/]+\/mrv-mp\//.test(hash())
const mpTab = (tab: string) => !!q(`#view .mp-tabs [data-tab="${tab}"].active`, undefined, document)
const onReport = () => /^#private\/ereports\/[^/]+/.test(hash())
const tableRows = () => [...document.querySelectorAll('#view tbody tr')].filter(r => visible(r) && !/No records found/i.test(r.textContent || '')).length
const pageText = () => document.querySelector('#view')?.textContent || ''
const t = (el: Element | null, hint: string): Target => (el ? [el, hint] : null)
const first = (...xs: Target[]): Target => xs.find(Boolean) ?? null
const fleetTable = () => q('#view .actbtn', /Actions/, document)?.closest('table') ?? null
const nav = (key: string, label: string) => t(q(`#privNav a[data-nav="${key}"]`, undefined, document), `Üst menüden <b>${label}</b>'e tıkla.`)

/* ---------- ortak adımlar ---------- */
const openShipStep: Step = {
  title: 'Gemi sayfasını aç',
  text: 'Tüm kayıtlar gemi sayfasından girilir. Filondan çalışacağın gemiyi seç.',
  find: () => first(
    t(menuItem('ship-edit'), '<b>Edit</b>\'e tıkla.'),
    t(menuParent(/^Ship/), '<b>Ship ›</b> üzerine gel.'),
    t(fleetTable(), 'Çalışacağın geminin satırındaki <b>Actions</b> butonuna tıkla.'),
    nav('myfleet', 'MY FLEET'),
  ),
  done: () => onShip(),
}
const shipTabStep = (tab: string, label: string, text: string): Step => ({
  title: `${label} sekmesi`,
  text,
  find: () => first(t(q(`#view [data-stab="${tab}"]`, undefined, document), `<b>${label}</b> sekmesine tıkla.`)),
  done: () => onShip(tab),
})
// "Ekle → pencereyi doldur → Save" adımı; birden çok satır eklenebilsin diye İleri ile geçilir
const addRowsStep = (o: { title: string; text: string; example?: string; add: () => HTMLElement | null; dialog: string; fill: string }): Step => ({
  title: o.title,
  text: o.text,
  example: o.example,
  next: true,
  find: () => first(
    t(dialogBox(o.dialog), o.fill),
    t(o.add(), `<b>${o.add()?.textContent?.trim()}</b> butonuna tıkla.${tableRows() ? ' Eklemen gereken başka satır yoksa <b>İleri</b>\'ye bas.' : ''}`),
  ),
})
// Sefer/liman penceresindeki bir sekme: önce sekmeye tıklat, sonra alanları anlat
const vfTabStep = (tab: string, label: string, text: string, fill: string, example?: string): Step => ({
  title: label,
  text,
  example,
  next: true,
  find: () => {
    const btn = inDialog(`[data-vt="${tab}"]`)
    if (btn && !btn.classList.contains('active')) return [btn, `<b>${label}</b> sekmesine tıkla.`]
    return t(dialogBox('#vfSave'), fill)
  },
})
const emissionRowsStep = (port: boolean): Step => ({
  title: 'Yakılan yakıtlar',
  text: port
    ? 'Limanda yakılan her yakıt için bir satır ekle. Port activity\'de geminin limanda ne yaptığını seç (rıhtımda, demirde…).'
    : 'Seferde yakılan her yakıt için bir satır ekle. Emisyonu sistem, yakıt miktarı ve yakıtın emisyon faktöründen kendisi hesaplar.',
  example: port
    ? 'Gas oil (MGO) · Auxiliary engine · AE1 · 6 ton · Port activity: At berth'
    : '1. satır: HFO · Main engine · ME1 · 420 ton<br>2. satır: Gas oil (MGO) · Auxiliary engine · AE1 · 25 ton',
  next: true,
  find: () => {
    if (dialogOpen('#emFuel')) return [dialogBox('#emFuel')!, '<b>Fuel type</b>: gemide gerçekten yaktığın yakıtı seç. <b>İzleme planındaki yakıtlarla aynı olmalı.</b> Kaynak türü, adı ve miktarı (ton) yaz, sonra <b>Save</b>.']
    const tab = inDialog('[data-vt="co2"]')
    if (tab && !tab.classList.contains('active')) return [tab, '<b>CO₂eq Emissions</b> sekmesine tıkla.']
    return t(inDialog('#vfAddEm'), '<b>Add emissions</b>\'a tıkla. Tüm yakıtları ekleyince <b>İleri</b>\'ye bas.')
  },
})
const saveRecordStep = (what: string): Step => ({
  title: 'Kaydet',
  text: `${what} kaydını kaydet. Pencere kapanınca kayıt tabloda görünür.`,
  find: () => t(inDialog('#vfSave'), 'Büyük pencerede <b>Save</b>\'e tıkla.'),
  done: () => !present('#vfSave'),
})
const resultStep = (text: string): Step => ({
  title: 'Sonuç',
  text,
  next: true,
  find: () => t(q('#shipTab table', undefined, document) ?? q('#shipTab', undefined, document), 'Hesaplanan değerleri buradan görebilirsin.'),
})
const openReportStep = (go: string, verb: string): Step => ({
  title: 'Raporu aç',
  text: 'Emisyon raporuna filodan ulaşılır.',
  find: () => first(
    t(menuItem(go), `<b>${verb}</b>'e tıkla.`),
    t(menuParent(/^MRV Emission Report/), '<b>MRV Emission Report ›</b> üzerine gel.'),
    t(fleetTable(), 'Geminin satırındaki <b>Actions</b> butonuna tıkla.'),
    nav('myfleet', 'MY FLEET'),
  ),
  done: () => onReport(),
})
const confirmTransition = (o: { title: string; text: string; trigger: string; label: string; ok: string; disabled: string }): Step => ({
  title: o.title,
  text: o.text,
  find: c => {
    if (dialogOpen(o.ok)) { c.seen = true; return [inDialog(o.ok)!, 'Açıklamayı oku ve <b>Confirm</b>\'e tıkla.'] }
    const b = q(`#view [data-er-transition="${o.trigger}"]`, undefined, document) as HTMLButtonElement | null
    if (b?.disabled) return [b, o.disabled]
    return t(b, `<b>${o.label}</b> butonuna tıkla.`)
  },
  done: c => !!c.seen && !present(o.ok),
})

const navStep = (key: string, label: string, title: string, text: string): Step => ({
  title, text, next: true,
  find: () => t(q(`#privNav a[data-nav="${key}"]`, undefined, document), label),
  skip: () => !q(`#privNav a[data-nav="${key}"]`, undefined, document),
})

/* ---------- görevler ---------- */
const TASKS: Task[] = [
  {
    id: 'intro', roles: ['company', 'verifier', 'authority', 'flagstate', 'sysadmin'],
    title: 'Ekranı tanı', desc: 'Menüler ve ana bölümler',
    steps: [
      { title: 'Hoş geldin', text: 'Bu rehber sistemi kullanırken sana adım adım yol gösterir. Halkayla gösterilen yere tıklarsın, rehber bir sonraki adıma kendisi geçer. İstediğin an kapatabilirsin.', next: true },
      { title: 'Ana menü', text: 'Üstteki menüden bölümler arasında geçersin. Gördüğün bölümler rolüne göre değişir.', next: true, find: () => t(q('#privNav', undefined, document), 'Ana menü') },
      navStep('myfleet', 'MY FLEET', 'Filo', 'MY FLEET: sorumlu olduğun gemiler. Her satırın <b>Actions</b> menüsünden gemiye, izleme planına ve emisyon raporuna ulaşırsın.'),
      navStep('mycompanies', 'MY COMPANIES', 'Şirketler', 'MY COMPANIES: şirket bilgilerin.'),
      navStep('oversight', 'OVERSIGHT', 'Denetim', 'OVERSIGHT: sana sunulmuş raporlar ve izleme planları burada listelenir.'),
      navStep('mplans', 'MONITORING PLANS', 'İzleme planları', 'MONITORING PLANS: sana sunulmuş izleme planları.'),
      navStep('ereports', 'EMISSION REPORTS', 'Emisyon raporları', 'EMISSION REPORTS: raporları filtreleyerek arayabilirsin.'),
      navStep('accreditations', 'ACCREDITATIONS', 'Akreditasyonlar', 'ACCREDITATIONS: doğrulayıcı kuruluşların akreditasyonları.'),
      navStep('config', 'CONFIG', 'Ayarlar', 'CONFIG: şirket bilgileri, kullanıcılar ve bildirim ayarları.'),
      navStep('support', 'SUPPORT', 'Destek', 'SUPPORT: sık sorulan sorular.'),
      { title: 'Hesap', text: 'Sağ üstte kim olarak giriş yaptığın yazar. Çıkış butonu da burada.', next: true, find: () => t(q('header .userbox', undefined, document), 'Hesap') },
      { title: 'Rehber her zaman burada', text: 'Bir işlemi yapmak istediğinde sol alttaki <b>Rehber</b> butonundan görevi seç.', next: true },
    ],
  },
  {
    id: 'mp', roles: ['company'],
    title: '1. İzleme planı oluştur', desc: 'Ölçüm ekipmanı, yakıtlar ve emisyon kaynakları',
    steps: [
      openShipStep,
      {
        title: 'İzleme planını aç',
        text: 'İzleme planı, gemide emisyonun nasıl ölçüleceğini anlatır. Rapor bu plana dayanır.',
        find: () => first(
          t(inDialog('#mpCreateYes'), 'Bu gemi için henüz plan yok. <b>Confirm</b> ile yeni plan oluştur.'),
          t(menuItem('Mrv'), '<b>MRV Monitoring Plan</b>\'ı seç.'),
          t(q('#view #mpMenu', undefined, document), 'Üst barda <b>Monitoring Plan ▾</b> butonuna tıkla.'),
        ),
        done: () => onMp(),
      },
      { title: 'Planın bölümleri', text: 'Plan sekmelerden oluşur. Rapor için şu üçü zorunlu ve bu sırayla doldurulur: <b>Measuring equipment → Fuel types and EF → Emission sources</b>.', next: true, find: () => t(q('#view .mp-tabs', undefined, document), 'Plan sekmeleri') },
      {
        title: 'Ölçüm ekipmanı sekmesi', text: 'Yakıt tüketimini ölçen cihazlar.',
        find: () => t(q('#view [data-tab="measuring-equipment"]', undefined, document), '<b>Measuring equipment</b> sekmesine tıkla.'),
        done: () => mpTab('measuring-equipment'),
      },
      addRowsStep({
        title: 'Ekipman ekle', text: 'Gemideki her ölçüm cihazı için bir satır ekle.',
        example: 'Name: Flow meter ME · Applied to: Fuel line', add: () => q('#view [data-monitoring-add]', undefined, document),
        dialog: '#eqName', fill: 'Cihazın adını yaz, nereye uygulandığını seç ve <b>Save</b>\'e bas.',
      }),
      {
        title: 'Yakıt türleri sekmesi', text: 'Gemide kullanılan yakıtlar ve emisyon faktörleri.',
        find: () => t(q('#view [data-tab="fuel-types"]', undefined, document), '<b>Fuel types and EF</b> sekmesine tıkla.'),
        done: () => mpTab('fuel-types'),
      },
      addRowsStep({
        title: 'Yakıt ekle',
        text: 'Gemide kullandığın her yakıt için bir satır ekle. Factor reference\'ta <b>Default</b> seçersen faktör standart değerle kendisi gelir.<br><b>Dikkat:</b> Buradaki yakıtlar, Emission sources\'ta seçeceğin yakıtlarla birebir aynı olmalı, yoksa sistem hata verir.',
        example: 'Fossil fuel · Heavy fuel oil (HFO) · Default → 3.114<br>Fossil fuel · Gas oil (MGO) · Default → 3.206',
        add: () => q('#view #mpAddFuel', undefined, document), dialog: '#ftType',
        fill: 'Fuel origin, Fuel type ve Factor reference seç, sonra <b>Save</b>.',
      }),
      {
        title: 'Emisyon kaynakları sekmesi', text: 'Yakıt yakan makineler (ana makine, jeneratör, kazan…).<br>Üstte "Fuel type(s)… not in line" hatası görüyorsan normal: kaynakları ekleyince kaybolur.',
        find: () => t(q('#view [data-tab="emission-sources"]', undefined, document), '<b>Emission sources</b> sekmesine tıkla.'),
        done: () => mpTab('emission-sources'),
      },
      addRowsStep({
        title: 'Kaynak ekle',
        text: 'Her makine için bir satır ekle: hangi yakıtı yaktığını, hangi yöntemle izlendiğini ve hangi ekipmanla ölçüldüğünü seç.',
        example: 'Main engine · ME1 · HFO · Method C · Flow meter ME · Default values · 2<br>Auxiliary engine · AE1 · MGO · Method C · Flow meter AE · Default values · 2',
        add: () => q('#view [data-monitoring-add]', undefined, document), dialog: '#srcType',
        fill: 'Kaynak türü ve adını yaz; <b>Fuel types</b> listesinden yalnız yakıt türleri sekmesinde eklediklerini seç; yöntem ve ekipmanı seç, <b>Save</b>.',
      }),
      { title: 'Plan hazır', text: 'İzleme planı tamam. Sayfada kırmızı bir hata mesajı varsa (ör. yakıtlar uyumsuz) ilgili sekmeye dönüp düzelt. Sıradaki görev: <b>Sefer emisyonu gir</b>.', next: true },
    ],
  },
  {
    id: 'voyage', roles: ['company'],
    title: '2. Sefer emisyonu gir', desc: 'Nereden nereye, ne kadar yakıt',
    steps: [
      openShipStep,
      shipTabStep('voyage', 'Voyage emissions', 'Geminin her seferi ayrı bir kayıttır.'),
      {
        title: 'Yeni sefer', text: 'Yeni bir sefer kaydı aç.',
        find: () => t(q('#view #shipTab [data-sv="add"]', undefined, document), '<b>Add Voyage emission</b>\'a tıkla.'),
        done: () => present('#vfDepC'),
      },
      {
        title: 'Kalkış ve varış',
        text: 'Kalkış/varış ülkesi, limanı ve tarih-saatleri gir. Sistem seferin AB kapsamında olup olmadığını limanlardan kendisi belirler.',
        example: 'Türkiye · Istanbul · 01-03-2025 08:00 → Netherlands (EEA State) · Rotterdam · 09-03-2025 14:00',
        find: () => t(dialogBox('#vfDepC'), 'Alanları doldur. Doldurunca diğer sekmeler açılır.'),
        done: () => present('#vfSave') && present('[data-vt="sea"]'),
      },
      vfTabStep('sea', 'Time at sea', 'Denizde geçen süre (saat): normal seyir ve demirde bekleme.', 'Saatleri gir, sonra <b>İleri</b>.', 'Regular navigation 192 · At anchorage 6'),
      vfTabStep('dist', 'Distance travelled', 'Kat edilen mesafe (deniz mili).', 'Mesafeyi gir, sonra <b>İleri</b>.', 'Regular navigation 3050 · On laden voyage 3050'),
      vfTabStep('cargo', 'Cargo and transport work', 'Taşınan yük (ton). Taşıma işi ve verimlilik bundan hesaplanır.', 'Yük miktarını gir, sonra <b>İleri</b>.', 'Cargo 18000'),
      emissionRowsStep(false),
      saveRecordStep('Sefer'),
      resultStep('Sefer tabloya eklendi. MRV, ETS ve DCS emisyonlarını sistem kendisi hesapladı. Sıradaki görev: <b>Liman emisyonu gir</b>.'),
    ],
  },
  {
    id: 'port', roles: ['company'],
    title: '3. Liman emisyonu gir', desc: 'Limanda beklerken yakılan yakıt',
    steps: [
      openShipStep,
      shipTabStep('port', 'Port emissions', 'Gemi limanda beklerken de yakıt yakar. Bu emisyon seferden ayrı girilir.'),
      {
        title: 'Yeni liman kaydı', text: 'Yeni bir liman kaydı aç.',
        find: () => t(q('#view #shipTab [data-sv="add"]', undefined, document), '<b>Add Port emission</b>\'a tıkla.'),
        done: () => present('#vfArrC'),
      },
      {
        title: 'Liman ve tarihler', text: 'Hangi limanda, ne zaman vardı ve ne zaman ayrıldı.',
        example: 'Netherlands (EEA State) · Rotterdam · varış 09-03-2025 14:00 · ayrılış 11-03-2025 10:00',
        find: () => t(dialogBox('#vfArrC'), 'Alanları doldur. Doldurunca diğer sekmeler açılır.'),
        done: () => present('#vfSave') && present('[data-vt="co2"]'),
      },
      emissionRowsStep(true),
      saveRecordStep('Liman'),
      resultStep('Liman kaydı eklendi, emisyonu hesaplandı. Sıradaki görev: <b>Yıllık emisyon oluştur</b>.'),
    ],
  },
  {
    id: 'annual', roles: ['company'],
    title: '4. Yıllık emisyon oluştur', desc: 'Sefer ve liman kayıtlarının yıllık toplamı',
    steps: [
      openShipStep,
      shipTabStep('annual', 'Annual emissions', 'Yılın tüm sefer ve liman kayıtları burada tek bir yıllık toplamda birleşir. Rapor bu toplamdan oluşur.'),
      {
        title: 'Yeni yıllık kayıt', text: 'Yıllık kaydı aç.',
        find: () => t(q('#view #addAnnualEmission', undefined, document), '<b>Add Annual emission</b>\'a tıkla.'),
        done: () => present('#afSave'),
      },
      {
        title: 'Dönem ve otomatik doldurma',
        text: 'Raporlama yılını seç. <b>Automatic data filling</b> o yılın sefer ve liman kayıtlarını toplar, elle girmen gerekmez.',
        example: 'Reporting period: 2025',
        find: c => {
          if (dialogOpen('#afConfirm')) { c.auto = true; return [inDialog('#afConfirm')!, '<b>Confirm</b>\'e tıkla.'] }
          const period = inDialog('#afPeriod') as HTMLSelectElement | null
          if (period && !period.value) return [period, '<b>Reporting period</b>\'u seç.']
          if (!c.auto) return t(inDialog('#afAuto'), '<b>Automatic data filling</b>\'e tıkla.')
          return t(inDialog('#afSave'), 'Toplamlar doldu. <b>Save</b>\'e tıkla.')
        },
        done: c => !!c.auto && !present('#afSave'),
      },
      resultStep('Yıllık toplam oluştu. Sıradaki görev: <b>Emisyon raporu oluştur</b>.'),
    ],
  },
  {
    id: 'report', roles: ['company'],
    title: '5. Emisyon raporu oluştur ve gönder', desc: 'Raporu hazırla, doğrulayıcıya gönder',
    steps: [
      openShipStep,
      {
        title: 'Yeni rapor', text: 'Yıllık verilerden resmi emisyon raporu oluşturulur.',
        find: () => first(
          t(menuItem('create-report'), '<b>Create</b>\'e tıkla.'),
          t(menuParent(/^MRV/), '<b>MRV ›</b> üzerine gel.'),
          t(q('#view #erMenu', undefined, document), 'Üst barda <b>Emission Report ▾</b> butonuna tıkla.'),
        ),
        done: () => present('#erParticularsPeriod') || onReport(),
      },
      {
        title: 'Raporlama dönemi', text: 'Raporun yılını seç. Bu yıl için yıllık emisyon kaydı olmalı.',
        example: 'Period: 2025',
        find: () => first(
          t(inDialog('#erPeriodConfirm'), '<b>Confirm</b>\'e tıkla.'),
          t(dialogBox('#erParticularsPeriod'), 'Dönemi seç ve <b>Save</b>\'e bas.'),
        ),
        done: () => onReport(),
      },
      { title: 'Rapor taslak olarak açıldı', text: 'Rapor <b>Draft</b> durumunda. Sekmelerde raporun bölümleri var; toplamlar yıllık kayıttan geldi.', next: true, find: () => t(q('#view .er-detail-summary', undefined, document), 'Raporun durumu ve özeti') },
      {
        title: 'Ekipman ve kaynakları plandan al',
        text: 'Ölçüm ekipmanları ve emisyon kaynakları izleme planından tek tıkla gelir, tekrar girilmez.',
        next: true,
        find: c => {
          if (dialogOpen('.modal-foot .btn')) {
            const ok = q('.modal-foot button', /^Confirm$/)
            if (ok) return [ok, '<b>Confirm</b>\'e tıkla.']
          }
          const tab = q('#view [data-er-tab="equipment"]', undefined, document)
          if (tab && !tab.classList.contains('active')) return [tab, '<b>Measuring equipment</b> sekmesine tıkla.']
          if (/Tables loaded from the monitoring plan/.test(pageText())) c.loaded = true
          return t(q('#view [data-monitoring-import]', undefined, document), c.loaded || tableRows() ? 'Tablolar plandan geldi. <b>İleri</b>\'ye bas.' : '<b>Load table from MP</b>\'ye tıkla.')
        },
      },
      confirmTransition({
        title: 'Doğrulayıcıya gönder',
        text: 'Rapor bağımsız doğrulayıcıya gider. Gönderildiği anda kilitlenir, şirket artık değiştiremez.',
        trigger: 'Gonder', label: 'Submit to Verifier', ok: '#erSubOk',
        disabled: 'Bu buton şu an kapalı: rapor zaten gönderilmiş ya da bu rapor için gemiye doğrulayıcı atanmamış.',
      }),
      { title: 'Gönderildi', text: 'Rapor <b>Submitted to Verifier</b> durumunda. Doğrulayıcı onayladığında <b>6. Raporu Komisyona sun</b> görevine geç.', next: true, find: () => t(q('#view .er-detail-summary', undefined, document), 'Durum burada görünür') },
    ],
  },
  {
    id: 'commission', roles: ['company'],
    title: '6. Raporu Komisyona sun', desc: 'Doğrulanmış raporu yetkili idareye gönder',
    steps: [
      openReportStep('er-edit', 'Edit'),
      { title: 'Doğrulama sonucu', text: 'Rapor durumu <b>Verified as Satisfactory</b> olmalı. Değilse doğrulayıcının onayını bekle.', next: true, find: () => t(q('#view .er-detail-summary', undefined, document), 'Rapor durumu') },
      confirmTransition({
        title: 'Komisyona sun',
        text: 'Doğrulanmış rapor yetkili idareye (Komisyon) sunulur ve süreç tamamlanır.',
        trigger: 'IdareyeSun', label: 'Submit to Commission', ok: '#erSubOk',
        disabled: 'Bu buton şu an kapalı: rapor henüz doğrulanmadı ya da zaten sunuldu.',
      }),
      { title: 'Tamamlandı', text: 'Rapor <b>Submitted to Commission</b> durumunda. Yetkili idare raporu kendi ekranında görür.', next: true },
    ],
  },
  {
    id: 'verify', roles: ['verifier'],
    title: 'Raporu doğrula', desc: 'Gelen raporu incele ve sonuçlandır',
    steps: [
      openReportStep('er-view', 'View'),
      { title: 'Raporu incele', text: 'Sekmeleri gez: gemi bilgileri, ölçüm ekipmanı, emisyon kaynakları ve toplamlar. Yalnız sana atanmış gemilerin raporlarını görürsün.', next: true, find: () => t(q('#view #er-detail-tabs', undefined, document), 'Rapor sekmeleri') },
      {
        title: 'Sonuç ver',
        text: 'Üç seçeneğin var:<br>• <b>Verified as Satisfactory</b>: rapor uygun, onayla.<br>• <b>Submit to Company</b>: düzeltme iste, rapor şirkete geri döner.<br>• <b>Not Compliant</b>: rapor uygun değil.',
        find: c => {
          if (dialogOpen('#erVOk')) { c.seen = true; return [inDialog('#erVOk')!, 'Açıklamayı oku ve <b>Confirm</b>\'e tıkla.'] }
          const b = q('#view [data-er-transition="Dogrula"]', undefined, document) as HTMLButtonElement | null
          if (b?.disabled) return [b, 'Butonlar kapalı: bu rapor şu an doğrulamada değil (henüz gönderilmemiş ya da zaten sonuçlanmış).']
          return t(b, "Rapor uygunsa <b>Verified as Satisfactory</b>'e tıkla. Diğer iki seçenek hemen yanında.")
        },
        done: c => !!c.seen && !present('#erVOk'),
      },
      { title: 'Tamamlandı', text: 'Kararın kaydedildi. Onayladıysan şirket raporu artık Komisyona sunabilir.', next: true, find: () => t(q('#view .er-detail-summary', undefined, document), 'Rapor durumu') },
    ],
  },
  {
    id: 'oversight', roles: ['authority'],
    title: 'Sunulan raporları incele', desc: 'Komisyona sunulmuş raporlar',
    steps: [
      { title: 'Denetim ekranı', text: 'Şirketlerin sunduğu raporlar burada listelenir. Yalnız sana sunulmuş raporları görürsün.', find: () => nav('oversight', 'OVERSIGHT'), done: () => /^#private\/oversight/.test(hash()) },
      { title: 'Rapor listesi', text: 'Her satırda gemi, dönem ve raporun durumu yer alır (ör. <b>Submitted to Commission</b>). Satırdaki <b>Actions</b> menüsünden raporu açabilirsin.', next: true, find: () => t(q('#view table', undefined, document), 'Sunulan raporlar') },
      { title: 'Emisyon raporları', text: 'EMISSION REPORTS bölümünde tüm raporları filtreleyerek arayabilirsin.', next: true, find: () => nav('ereports', 'EMISSION REPORTS') },
    ],
  },
]

/* ---------- motor ---------- */
const KEY = 'mrvGuide'
let task: Task | null = null
let idx = 0
let ctx: Ctx = {}
let lastSig = ''
let lastEl: Element | null = null
let showExample = false
let dir = 1
let timer = 0
let ring: HTMLDivElement, card: HTMLDivElement, btn: HTMLButtonElement, list: HTMLDivElement

const role = () => document.body.dataset.role || ''
const isPrivate = () => !document.body.classList.contains('public') && !!role()
function save() { try { task ? sessionStorage.setItem(KEY, JSON.stringify({ id: task.id, i: idx })) : sessionStorage.removeItem(KEY) } catch { /* yok */ } }

function start(t: Task, i = 0) { task = t; idx = i; ctx = {}; lastSig = ''; showExample = false; list.hidden = true; save(); tick() }
function stop() { task = null; save(); ring.hidden = true; card.hidden = true; lastEl = null }
function go(i: number) {
  if (!task) return
  if (i >= task.steps.length) return stop()
  dir = i < idx ? -1 : 1
  idx = Math.max(0, i); ctx = {}; lastSig = ''; showExample = false; save(); tick()
}

function placeRing(el: Element | null) {
  if (!el || !visible(el)) { ring.hidden = true; return }
  const r = el.getBoundingClientRect()
  ring.hidden = false
  Object.assign(ring.style, { left: `${r.left - 4}px`, top: `${r.top - 4}px`, width: `${r.width + 8}px`, height: `${r.height + 8}px` })
  if (el !== lastEl && (r.bottom < 0 || r.top > innerHeight || r.right < 0 || r.left > innerWidth)) el.scrollIntoView({ block: 'center', behavior: 'smooth' })
  // kart hedefin üstüne binmesin: sol altı kaplıyorsa sağ alta geç
  const w = card.offsetWidth || 360, h = card.offsetHeight || 220
  const hitsLeft = r.left < 16 + w && r.bottom > innerHeight - 16 - h
  card.classList.toggle('right', hitsLeft)
}

function renderCard(step: Step, hint: string) {
  const n = task!.steps.length
  card.innerHTML = `
    <div class="gd-head"><span>${task!.title}</span><span class="gd-count">${idx + 1} / ${n}</span><button class="gd-x" data-g="close" aria-label="Kapat">×</button></div>
    <div class="gd-body">
      <h4>${step.title}</h4>
      <p>${step.text}</p>
      ${hint ? `<p class="gd-hint">👉 ${hint}</p>` : ''}
      ${step.example ? `<button class="gd-link" data-g="ex">${showExample ? 'Örneği gizle' : 'Örnek göster'}</button>${showExample ? `<div class="gd-ex">${step.example}<small>Yalnız örnektir, kendi değerlerini gir.</small></div>` : ''}` : ''}
    </div>
    <div class="gd-foot">
      <button class="gd-btn" data-g="back"${idx ? '' : ' disabled'}>‹ Geri</button>
      <button class="gd-btn" data-g="tasks">Görevler</button>
      ${step.next || !step.find ? `<button class="gd-btn primary" data-g="next">${idx === n - 1 ? 'Bitir' : 'İleri ›'}</button>` : `<button class="gd-btn" data-g="next" title="Bu adımı atla">Atla</button>`}
    </div>`
}

function tick() {
  btn.hidden = !isPrivate()
  if (!isPrivate()) { if (task) stop(); list.hidden = true; return }
  if (!task) { ring.hidden = true; card.hidden = true; return }
  if (!task.roles.includes(role())) return stop()
  const step = task.steps[idx]
  if (step.skip && step.skip()) { if (idx + dir < 0) dir = 1; go(idx + dir); return }
  const target = step.find ? step.find(ctx) : null
  if (step.done && step.done(ctx)) { go(idx + 1); return }
  card.hidden = false
  const hint = target ? target[1] : step.find && !step.next ? 'Bu adımın ekranı açık değil. <b>Geri</b> ile önceki adıma dönebilirsin.' : ''
  const sig = `${task.id}|${idx}|${hint}|${showExample}`
  if (sig !== lastSig) { renderCard(step, hint); lastSig = sig }
  placeRing(target ? target[0] : null)
  lastEl = target ? target[0] : null
}

function openList() {
  const tasks = TASKS.filter(x => x.roles.includes(role()))
  list.innerHTML = `
    <div class="gd-head"><span>Rehber</span><button class="gd-x" data-g="lclose" aria-label="Kapat">×</button></div>
    <div class="gd-body">
      <p>Ne yapmak istiyorsun? Bir görev seç, sana adım adım göstereyim.</p>
      ${role() === 'company' ? '<p class="gd-note">Sıra önemli: izleme planı → sefer → liman → yıllık → rapor.</p>' : ''}
      <ul class="gd-tasks">${tasks.map(x => `<li><button data-task="${x.id}"><b>${x.title}</b><small>${x.desc}</small></button></li>`).join('')}</ul>
    </div>`
  list.hidden = false
}

export function startGuide() {
  if (document.getElementById('gdBtn')) return
  ring = Object.assign(document.createElement('div'), { id: 'gdRing', hidden: true })
  card = Object.assign(document.createElement('div'), { id: 'gdCard', hidden: true })
  list = Object.assign(document.createElement('div'), { id: 'gdList', hidden: true })
  btn = Object.assign(document.createElement('button'), { id: 'gdBtn', hidden: true, type: 'button' })
  btn.innerHTML = '<span aria-hidden="true">?</span> Rehber'
  document.body.append(ring, card, list, btn)

  btn.onclick = () => { if (!list.hidden) { list.hidden = true; return } stop(); openList() }
  list.addEventListener('click', e => {
    const el = (e.target as Element).closest('[data-task],[data-g]') as HTMLElement | null
    if (!el) return
    if (el.dataset.g === 'lclose') { list.hidden = true; return }
    const tk = TASKS.find(x => x.id === el.dataset.task)
    if (tk) start(tk)
  })
  card.addEventListener('click', e => {
    const g = ((e.target as Element).closest('[data-g]') as HTMLElement | null)?.dataset.g
    if (g === 'close') stop()
    else if (g === 'back') go(idx - 1)
    else if (g === 'next') go(idx + 1)
    else if (g === 'tasks') { stop(); openList() }
    else if (g === 'ex') { showExample = !showExample; tick() }
  })

  try {
    const saved = JSON.parse(sessionStorage.getItem(KEY) || 'null')
    const tk = saved && TASKS.find(x => x.id === saved.id)
    if (tk) { task = tk; idx = saved.i || 0 }
  } catch { /* yok */ }
  timer = window.setInterval(tick, 200)
  addEventListener('resize', tick)
  addEventListener('scroll', () => placeRing(lastEl), true)
}
export function stopGuideTimer() { clearInterval(timer) }
