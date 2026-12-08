// @ts-nocheck
// Türkçe sözlük: İngilizce arayüz metni → Türkçe. Tam ifadeler frontend/src/i18n/*.json dosyalarındadır.
import server from '../i18n/tr-server.json'
import ui from '../i18n/tr-ui.json'
import ui2 from '../i18n/tr-ui2.json'
// ülke adları (liman sözlüğünün ülke listesi; Unicode CLDR Türkçe adları)
import countries from '../i18n/tr-countries.json'

export const TR = { ...countries, ...ui2, ...ui, ...server }

const NOUN = {
  documents: 'Belgeler', document: 'Belge', 'document version': 'Belge sürümü', users: 'Kullanıcılar', 'user account': 'Kullanıcı hesabı', user: 'Kullanıcı', history: 'Geçmiş', 'data history': 'Veri geçmişi',
  messages: 'Mesajlar', message: 'Mesaj', announcement: 'Duyuru', accreditations: 'Akreditasyonlar', accreditation: 'Akreditasyon', 'flag state accounts': 'Bayrak Devleti hesapları', flags: 'Bayraklar', account: 'Hesap',
  'emission report': 'Emisyon raporu', 'FuelEU report': 'FuelEU raporu', report: 'Rapor', 'report status': 'Rapor durumu', status: 'Durum', 'monitoring plan': 'İzleme planı', 'monitoring plans': 'İzleme planları',
  'verification report': 'Doğrulama raporu', 'verification reports': 'Doğrulama raporları', 'compliance balance': 'Uyum bakiyesi', 'Initial Compliance Balance': 'Başlangıç Uyum Bakiyesi', verifier: 'Doğrulayıcı', verifiers: 'Doğrulayıcılar',
  company: 'Şirket', ships: 'Gemiler', request: 'Talep', 'partnership request': 'Ortaklık talebi', partnership: 'Ortaklık', password: 'Parola', values: 'Değerler', file: 'Dosya', 'saved filter': 'Kayıtlı filtre', record: 'Kayıt', records: 'Kayıtlar',
  entry: 'Kayıt', observation: 'Gözlem', 'voyage emissions': 'Sefer emisyonları', 'port emissions': 'Liman emisyonları', 'annual emissions': 'Yıllık emisyonlar', 'reporting periods': 'Raporlama dönemleri', 'data from the monitoring plan': 'İzleme planı verisi',
}
const VERB = { loaded: 'yüklenemedi', saved: 'kaydedilemedi', deleted: 'silinemedi', updated: 'güncellenemedi', sent: 'gönderilemedi', found: 'bulunamadı', changed: 'değiştirilemedi', created: 'oluşturulamadı', generated: 'oluşturulamadı', recorded: 'kaydedilemedi', reset: 'sıfırlanamadı', assigned: 'atanamadı', confirmed: 'onaylanamadı', activated: 'etkinleştirilemedi', uploaded: 'yüklenemedi', downloaded: 'indirilemedi', published: 'yayımlanamadı', dismissed: 'kapatılamadı', recalculated: 'yeniden hesaplanamadı', validated: 'doğrulanamadı', submitted: 'gönderilemedi', reported: 'bildirilemedi', completed: 'tamamlanamadı', read: 'okunamadı' }
const VERB2 = { load: 'yüklenemedi', save: 'kaydedilemedi', delete: 'silinemedi', update: 'güncellenemedi', send: 'gönderilemedi', create: 'oluşturulamadı', generate: 'oluşturulamadı', open: 'açılamadı', clone: 'kopyalanamadı', dismiss: 'kapatılamadı' }

// Dinamik metinler: [düzenli ifade, (yakalananlar..., tx) => çeviri]; tx bir parçayı (alan adı, durum, liste) sözlükten çevirir.
// Sıra önemlidir: ilk eşleşen kullanılır.
export const TR_PATTERNS = [
  [/^Welcome (.+)$/, a => `Hoş geldiniz, ${TR[a] ?? a}`],   // demo hesabının İngilizce adı ("Company Administrator") Türkçesine döner
  // liman sözlüğü (sunucu mesajları)
  [/^The (departure port|arrival port|port) '(.+)' is not in the port list\. Choose it from the list or enter its UN\/LOCODE \(e\.g\. NLRTM\)\.$/,
    (f, a) => `${f === 'departure port' ? 'Kalkış limanı' : f === 'arrival port' ? 'Varış limanı' : 'Liman'} '${a}' liman listesinde yok. Listeden seçin ya da UN/LOCODE kodunu yazın (ör. NLRTM).`],
  [/^Several ports are called '(.+)' \((.+)\); enter the UN\/LOCODE of the (departure port|arrival port|port)\.$/,
    (a, b, f) => `'${a}' adında birden çok liman var (${b}); ${f === 'departure port' ? 'kalkış limanının' : f === 'arrival port' ? 'varış limanının' : 'limanın'} UN/LOCODE kodunu yazın.`],
  [/^Port emissions are reported only for ports in the EEA; (.+) is outside the EEA\.$/, a => `Liman emisyonu yalnız AEA limanları için raporlanır; ${a} AEA dışında.`],
  // kural profilleri
  [/^There is no approved rule version for (MRV|ETS|DCS) on ([\d.]+); no calculation was made\.$/, (r, d) => `${d} tarihi için onaylı ${r} kural sürümü yok; hesap yapılmadı.`],
  [/^Rule versions: (.+)$/, v => `Kural sürümleri: ${v}`],
  [/^This voyage is part of the (MRV|ETS|DCS|FuelEU) emission report for (\d{4}), which has been submitted; its content is locked\. The correction is made in a new revision of the report\.$/,
    (r, y) => `Bu sefer ${y} ${r} emisyon raporunda ve rapor gönderilmiş; içeriği kilitli. Düzeltme raporun yeni revizyonunda yapılır.`],
  [/^The rule version name (.+) is already used\.$/, a => `${a} kural sürümü adı zaten kullanılıyor.`],
  [/^Another approved (MRV|ETS|DCS) rule version is valid from ([\d.]+); only one version can be in force on a date\.$/, (r, d) => `${d} tarihinden geçerli başka bir onaylı ${r} kural sürümü var; bir tarihte yalnız bir sürüm yürürlükte olabilir.`],
  [/^(\w+): emission factors must be between 0 and 10 t per t of fuel \(CH₄ and N₂O at most 1\)\.$/, a => `${a}: emisyon faktörleri 0 ile 10 t / t yakıt arasında olmalıdır (CH₄ ve N₂O en çok 1).`],
  [/^(\w+): whether the fuel is methane based is defined by the software\.$/, a => `${a}: yakıtın metan tabanlı olup olmadığı yazılımda tanımlıdır.`],
  [/^(\w+): enter a fuel name \(at most 100 characters\)\.$/, a => `${a}: yakıt adını yazın (en çok 100 karakter).`],
  [/^Coverage rate: (.+)$/, (a, tx) => `Kapsam oranı: ${tx(a)}`],
  [/^Methane slip: (.+)$/, (a, tx) => `Metan kayması: ${tx(a)}`],
  [/^ETS phase-in rate (\d{4})$/, a => `ETS geçiş oranı ${a}`],
  [/^Emission factor: (\S+) (CO₂|CH₄|N₂O)$/, (f, g) => `Emisyon faktörü: ${f} ${g}`],
  [/^Fuel name: (\S+)$/, a => `Yakıt adı: ${a}`],
  [/^Changes compared with the previous version$/, () => 'Önceki sürümle karşılaştırma'],
  [/^Changes compared with (.+)$/, a => `${a} ile karşılaştırma`],
  [/^If approved, (\d+) recorded voyage\(s\) dated from (.+) were calculated with another version; (\d+) draft report\(s\) would be recalculated by the company and (\d+) submitted report\(s\) would go through the revision route\. No calculation changes by itself\.$/,
    (v, d, a, b) => `Onaylanırsa ${d} ve sonrasına ait ${v} kayıtlı sefer başka bir sürümle hesaplanmış durumda; ${a} taslak rapor şirket tarafından yeniden hesaplanır, ${b} sunulmuş rapor revizyon yolundan geçer. Hiçbir hesap kendiliğinden değişmez.`],
  // listeler ve sayaçlar
  [/^Displaying (\d+) - (\d+) of (\d+)$/, (a, b, c) => `${c} kayıttan ${a} - ${b} arası gösteriliyor`],
  [/^Page (\d+) of (\d+)$/, (a, b) => `Sayfa ${a} / ${b}`],
  [/^of (\d+)$/, a => `/ ${a}`],
  [/^Overdue by (\d+) days?$/, a => `${a} gün gecikti`],
  [/^(\d+) days? left$/, a => `${a} gün kaldı`],
  [/^(\d+) days?$/, a => `${a} gün`],
  [/^Due today$/, () => 'Son gün bugün'],
  // zorunlu alanlar ve doğrulama
  [/^Please fill in the mandatory fields: (.+?)\.?$/, (f, tx) => `Lütfen zorunlu alanları doldurun: ${tx(f)}.`],
  [/^Please fill in: (.+?)\.?$/, (f, tx) => `Lütfen doldurun: ${tx(f)}.`],
  [/^Please complete the mandatory ship particulars before creating a monitoring plan: (.+?)\.?$/, (f, tx) => `İzleme planı oluşturmadan önce zorunlu gemi bilgilerini tamamlayın: ${tx(f)}.`],
  [/^Line (\d+): (.+)$/, (n, m, tx) => `Satır ${n}: ${tx(m)}`],
  [/^Unknown fuel type: (.+)$/, a => `Bilinmeyen yakıt türü: ${a}`],
  [/^Unknown machine type: (.+)$/, a => `Bilinmeyen makine türü: ${a}`],
  [/^Unknown voyage category: (.+)$/, a => `Bilinmeyen sefer kategorisi: ${a}`],
  [/^unknown fuel '(.+)'\.$/, a => `bilinmeyen yakıt '${a}'.`],
  [/^unknown category '(.+)'\.$/, a => `bilinmeyen kategori '${a}'.`],
  [/^unknown machine '(.+)'\.$/, a => `bilinmeyen makine '${a}'.`],
  [/^mass must be greater than zero\.$/, () => 'kütle sıfırdan büyük olmalıdır.'],
  [/^this voyage line is already recorded\.$/, () => 'bu sefer satırı zaten kayıtlı.'],
  [/^Unknown ship type '(.+)'\. Choose one of: (.+)$/, (a, b) => `Bilinmeyen gemi tipi '${a}'. Şunlardan birini seçin: ${b}`],
  // sunucu mesajları (ad / tarih içeren)
  [/^A Flag State account for (.+) is already registered\. Only one self registered account is allowed per country; please contact your country's self registered user to create an account for you\.$/,
    a => `${a} için zaten bir Bayrak Devleti hesabı kayıtlı. Her ülke için yalnız bir kayıtlı hesap açılabilir; hesap açılması için ülkenizin kayıtlı kullanıcısıyla iletişime geçin.`],
  [/^A Flag State account for (.+) is already registered\. Only one self registered account is allowed per country\.$/,
    a => `${a} için zaten bir Bayrak Devleti hesabı kayıtlı. Her ülke için yalnız bir kayıtlı hesap açılabilir.`],
  [/^Ships flying the flag of (.+) are overseen by the national Administering Authority\. A Flag State account cannot be registered for (.+)\.$/,
    (a, b) => `${a} bayraklı gemileri ulusal Yetkili İdare izler. ${b} için Bayrak Devleti hesabı açılamaz.`],
  [/^A password reset email has been sent to (.+)\.$/, a => `${a} adresine parola sıfırlama e-postası gönderildi.`],
  [/^Ship and Company effect date overlaps the previous company's responsibility period, which ended on (.+?)\. Please choose a date on or after (.+)\.$/,
    (a, b) => `Gemi ve şirket geçerlilik tarihi, ${a} tarihinde biten önceki şirketin sorumluluk dönemiyle çakışıyor. Lütfen ${b} ya da sonrasında bir tarih seçin.`],
  [/^The entered Initial Compliance Balance differs from the calculated value \((.+) t CO2eq\)\. Please explain the correction in Observations\.$/,
    a => `Girilen Başlangıç Uyum Bakiyesi hesaplanan değerden (${a} t CO2eq) farklı. Lütfen düzeltmenin gerekçesini Gözlemler alanına yazın.`],
  [/^This action is not available for a partnership in status (.+)\.$/, (a, tx) => `Bu işlem ${tx(a)} durumundaki ortaklık için yapılamaz.`],
  [/^Voyage or port emissions changed after this report was created \(report total (.+) t, current (.+) t\)\. Recalculate the report\.$/,
    (a, b) => `Rapor oluşturulduktan sonra sefer ya da liman emisyonları değişti (rapor toplamı ${a} t, güncel ${b} t). Raporu yeniden hesaplayın.`],
  [/^The annual emissions changed after this report was created \(report total (.+) t, current (.+) t\)\. Recalculate the report\.$/,
    (a, b) => `Rapor oluşturulduktan sonra yıllık emisyonlar değişti (rapor toplamı ${a} t, güncel ${b} t). Raporu yeniden hesaplayın.`],
  // mesaj panosu (sunucu olayları)
  [/^Emission report (.+) \(IMO (\d+)\) (\d{4}): (.+?)\.(?: (.*))?$/, (s, i, y, w, n, tx) => `Emisyon raporu ${s} (IMO ${i}) ${y}: ${tx(w)}.${n ? ' ' + n : ''}`],
  [/^Monitoring plan (.+) \(IMO (\d+)\): (.+?)\.(?: (.*))?$/, (s, i, w, n, tx) => `İzleme planı ${s} (IMO ${i}): ${tx(w)}.${n ? ' ' + n : ''}`],
  [/^Verifier (.+) has accepted your partnership request\.?$/, a => `Doğrulayıcı ${a} ortaklık talebinizi kabul etti.`],
  [/^Verifier (.+) has rejected your partnership request\.?$/, a => `Doğrulayıcı ${a} ortaklık talebinizi reddetti.`],
  [/^Verifier (.+) has revoked the partnership with (.+?)\.?$/, (a, b) => `Doğrulayıcı ${a}, ${b} ile ortaklığı iptal etti.`],
  [/^Verifier (.+) has re-established the partnership with (.+?)\.?$/, (a, b) => `Doğrulayıcı ${a}, ${b} ile ortaklığı yeniden kurdu.`],
  [/^Company (.+) has requested a partnership agreement to (.+?)\.?$/, (a, b) => `Şirket ${a}, ${b} ile ortaklık talep etti.`],
  [/^Company (.+) has deleted the partnership with (.+?)\.?$/, (a, b) => `Şirket ${a}, ${b} ile ortaklığı sildi.`],
  [/^The System Administrator has changed the accreditation status of (.+) \((.+)\) to (.+)\.$/, (a, b, c, tx) => `Sistem Yöneticisi ${a} (${b}) akreditasyon durumunu ${tx(c)} olarak değiştirdi.`],
  [/^The System Administrator has confirmed your legal mandate as representative of (.+)'s flag\(s\)\.$/, a => `Sistem Yöneticisi ${a} bayrağının temsilcisi olarak yasal yetkinizi onayladı.`],
  [/^New Flag State account pending confirmation: (.+)\.$/, a => `Onay bekleyen yeni Bayrak Devleti hesabı: ${a}.`],
  [/^Ships not found reported by company (.+): (.+)\.$/, (a, b) => `${a} şirketinin bildirdiği bulunamayan gemiler: ${b}.`],
  [/^Ship (.+) \(IMO (\d+)\) has been reported in wrong company for (.+) by company (.+)\.$/, (s, i, sc, c) => `Gemi ${s} (IMO ${i}), ${c} şirketi tarafından ${sc} kapsamında yanlış şirkette kayıtlı olarak bildirildi.`],
  [/^Ship (.+) \(IMO (\d+)\) has been released from the current company for (.+)\. You can now add the ship to your fleet\.$/, (s, i, sc) => `Gemi ${s} (IMO ${i}), ${sc} kapsamında mevcut şirketten bırakıldı. Artık gemiyi filonuza ekleyebilirsiniz.`],
  // gemi / rapor / plan bildirim bantları
  [/^Ship (.+) Emission Report (\d{4}) (.+)$/, (s, y, w, tx) => `${s} gemisinin ${y} emisyon raporu: ${tx(w)}`],
  [/^Ship (.+) Monitoring Plan (.+)$/, (s, w, tx) => `${s} gemisinin izleme planı: ${tx(w)}`],
  [/^Ship (.+) VR on ER (\d{4}) Satisfactory\. DoC is available$/, (s, y) => `${s} gemisinin ${y} doğrulama raporu Uygun. Uygunluk belgesi hazır`],
  [/^Ship (.+) \(IMO (\d*)\)$/, (s, i) => `Gemi ${s} (IMO ${i})`],
  [/^Ship claimed by other company for (.+)$/, a => `Gemi ${a} kapsamında başka bir şirkette`],
  [/^Ship "(.+)" IMO "(\d+)" will be removed from your (.+) fleet list\.$/, (s, i, f) => `"${s}" gemisi (IMO "${i}") ${f} filonuzdan çıkarılacak.`],
  [/^The new company claiming the responsibility of the ship "(.+)" will have access to its latest verified Emission Report and Document of Compliance;$/, s => `"${s}" gemisinin sorumluluğunu üstlenen şirket, son doğrulanmış emisyon raporuna ve uygunluk belgesine erişebilir;`],
  [/^Current Verifier "(.+)" will no longer be associated to the ship;$/, v => `Mevcut doğrulayıcı "${v}" artık gemiyle ilişkili olmayacak;`],
  [/^The following ship particulars are different from those recorded in the Ship page: \[(.+)\]$/, (a, tx) => `Şu gemi bilgileri Gemi sayfasındakilerden farklı: [${tx(a)}]`],
  [/^Please confirm that this Emission Report refers to the Reporting period (\d{4})\.$/, y => `Bu emisyon raporunun ${y} raporlama dönemine ait olduğunu onaylayın.`],
  [/^(\d+) (?:ships?|Ships) found in My Fleet list$/, n => `Filom listesinde bulunan gemi: ${n}`],
  [/^(\d+) Ships not found in My Fleet list$/, n => `Filom listesinde bulunamayan gemi: ${n}`],
  // sayaç ve bilgi mesajları
  [/^Filter "(.+)" applied$/, a => `"${a}" filtresi uygulandı`],
  [/^Filter "(.+)" saved$/, a => `"${a}" filtresi kaydedildi`],
  [/^✓ (\d+) record\(s\) uploaded$/, n => `✓ ${n} kayıt yüklendi`],
  [/^— (\d+) line\(s\) skipped: (.+)$/, (n, m, tx) => `— ${n} satır atlandı: ${m.split('; ').map(tx).join('; ')}`],
  [/^Announcement published to (\d+) user\(s\)\.$/, n => `Duyuru ${n} kullanıcıya yayımlandı.`],
  [/^Publish this announcement to: (.+)\?$/, (a, tx) => `Duyuru şu kitleye yayımlansın mı: ${tx(a)}?`],
  [/^Send a password reset email to (.+)\?$/, a => `${a} adresine parola sıfırlama e-postası gönderilsin mi?`],
  [/^Account history — (.+)$/, a => `Hesap geçmişi — ${a}`],
  [/^(\d+) messages dismissed\.$/, n => `${n} mesaj kapatıldı.`],
  [/^is not supported yet\. The file "(.+)" has$/, a => `henüz desteklenmiyor. "${a}" dosyası`],
  [/^On or after (.+) \(end of the previous company's responsibility\)$/, a => `${a} ya da sonrası (önceki şirketin sorumluluğunun bitişi)`],
  // resmî belgeler (VR, DoC, rapor, plan)
  [/^(.+) — Document of Compliance$/, s => `${s} — Uygunluk Belgesi`],
  [/^(.+) — Verification Report v(\d+)$/, (s, v) => `${s} — Doğrulama Raporu v${v}`],
  [/^Verification Report v(\d+)$/, v => `Doğrulama Raporu v${v}`],
  [/^(.+) VERIFICATION REPORT$/, s => `${s} DOĞRULAMA RAPORU`],
  [/^(.+) MONITORING PLAN$/, s => `${s} İZLEME PLANI`],
  [/^(.+) — (MRV|FEU|Fuel EU|FuelEU) Monitoring Plan \(all tabs\)$/, (s, r) => `${s} — ${r} İzleme Planı (tüm sekmeler)`],
  [/^(.+) (MRV|FEU) Monitoring Plan ([\d.]+)$/, (s, r, v) => `${s} ${r} İzleme Planı ${v}`],
  [/^(Emission Report|FuelEU Report)(.*) — (?:document )?version current \(revision (\d+)\)$/, (k, s, r, tx) => `${tx(k)}${s} — güncel sürüm (revizyon ${r})`],
  [/^(Emission Report|FuelEU Report)(.*) — (?:document )?version (\d+)$/, (k, s, v, tx) => `${tx(k)}${s} — sürüm ${v}`],
  [/^(Voyage emissions|Port emissions|Annual emissions|MP revision) — IMO (\d+)$/, (k, i, tx) => `${tx(k)} — IMO ${i}`],
  [/^This is to certify that the ship (.+) emissions report covering the reporting period (\d{4})$/, (s, y) => `İşbu belge, ${s} gemisinin ${y} raporlama dönemine ait emisyon raporunun`],
  [/^This document of compliance has been issued on (.+)$/, a => `Bu uygunluk belgesi ${a} tarihinde düzenlenmiştir`],
  [/^This document of compliance is linked to emissions report (.+) and is valid until (.+)$/, (a, b) => `Bu uygunluk belgesi ${a.trim()} emisyon raporuna bağlıdır ve ${b} tarihine kadar geçerlidir`],
  [/^This document shall be kept on board the vessel from 30 June (\d{4})$/, y => `Bu belge 30 Haziran ${y} tarihinden itibaren gemide bulundurulur`],
  [/^This Verification Report states that the (\d{4}) Emission Report for (.+), IMO (\d+),$/, (y, s, i) => `Bu doğrulama raporuna göre ${s} (IMO ${i}) gemisinin ${y} emisyon raporu`],
  [/^(.+) Verification Report, version (\d+), (.+)$/, (s, v, d) => `${s} Doğrulama Raporu, sürüm ${v}, ${d}`],
  [/^Version ([\d.]+), generated on (.+)$/, (v, d) => `Sürüm ${v}, oluşturulma ${d}`],
  [/^Version ([\d.]+), (.+)$/, (v, d) => `Sürüm ${v}, ${d}`],
  [/^(.*)MP Status (.+)$/, (a, b, tx) => `${a}MP durumu: ${tx(b)}`],
  [/^Assessed by (.+)$/, a => `Değerlendiren: ${a}`],
  [/^Automatic version before XML upload \((.+)\)\.$/, a => `XML yüklemesinden önceki otomatik sürüm (${a}).`],
  // kalıp parçaları
  [/^(.+) \(EEA State\)$/, (a, tx) => `${tx(a)} (AEA ülkesi)`],
  [/^((?:From voyages|Occurred within).+?) (CH₄|CO₂|N₂O|CO₂eq)( stored| utilised)?$/, (a, g, k, tx) => `${tx(a)} ${g}${k === ' stored' ? ' (depolanan)' : k === ' utilised' ? ' (kullanılan)' : ''}`],
  [/^(Company|Verifier|Flag|Administering Authority), (.+)$/, (a, b, tx) => `${tx(a)}, ${b === 'Created' ? 'Oluşturulan kullanıcı' : tx(b)}`],
  [/^(Fossil fuel|Non-fossil fuel) · (.+?) · Default: (.+)$/, (a, b, c, tx) => `${tx(a)} · ${tx(b)} · Varsayılan: ${c}`],
  // son tarih hatırlatması (mesaj panosu; zamanlanmış iş)
  [/^submission deadline to the Administering Authority in (\d+) days? \((.+)\)$/, (n, d) => `Yetkili İdareye sunum için son tarihe ${n} gün kaldı (${d})`],
  // durum geçişi (veri geçmişi): "Draft → Submitted to Verifier" — iki ucu ayrı ayrı çevrilir
  [/^(.+?) → (.+)$/, (a, b, tx) => `${tx(a)} → ${tx(b)}`],
  // sunucu hatası + takip numarası
  [/^(.+) \(Error code: ([A-Za-z0-9._-]+)\)$/, (m, c, tx) => `${tx(m)} (Hata kodu: ${c})`],
  // genel hata mesajları: "The X could not be loaded." / "Could not load the X."
  [/^The (.+) could not be (loaded|saved|deleted|updated|sent|found|changed|created|generated|recorded|reset|assigned|confirmed|activated|uploaded|downloaded|published|dismissed|recalculated|validated|submitted|reported|completed|read)\.$/,
    (n, v) => `${NOUN[n] || 'Kayıt'} ${VERB[v]}.`],
  [/^Could not (load|save|delete|update|send|create|generate|open|clone|dismiss) (?:the |a )?(.+?)(?:: Failed to fetch)?\.?$/, (v, n) => `${NOUN[n] || 'Kayıt'} ${VERB2[v]}.`],
  [/^Edit (\d{4})$/, y => `${y} kaydını düzenle`],
  [/^(MRV|FEU) (\d{4}) \(current\)$/, (r, y) => `${r} ${y} (bu rapor)`],
  [/^Emission Report (\d{4})$/, y => `Emisyon Raporu ${y}`],
  // durum / üye (kısa)
  [/^MRV: (.+)$/, (a, tx) => `MRV: ${tx(a)}`],
  [/^FEU: (.+)$/, (a, tx) => `FEU: ${tx(a)}`],
  [/^MRV\/FEU: (.+)$/, (a, tx) => `MRV/FEU: ${tx(a)}`],
]
