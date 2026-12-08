# Mimari kararlar

Bu dosya backend'in "neden böyle?" sorularına cevap verir. Her karar bir kez yazılır; değişirse yeni bir kayıt eklenir,
eskisi silinmez.

---

## KK-001 — Katmanlar ve bağımlılık yönü

**Karar:** `Domain ← Infrastructure ← Application ← Api`

| Katman | İçerik |
|---|---|
| `MrvTr.Domain` | Varlıklar, durum makineleri (`EmissionReportWorkflow`, `MonitoringPlanWorkflow`), hesap motoru. Hiçbir şeye bağımlı değil. |
| `MrvTr.Infrastructure` | EF Core `MrvTrDbContext`, veritabanı göçleri, Identity kullanıcısı. |
| `MrvTr.Application` | İş kuralları: "kim, hangi kayda, ne yapabilir; yaparsa ne olur". HTTP'yi bilmez. |
| `MrvTr.Api` | HTTP: oturum, istek/yanıt biçimi, controller'lar. Controller yalnız çeviri yapar. |

**Neden servis katmanı veritabanına doğrudan erişiyor (araya bir arayüz konmadı)?** Ders kitabı yaklaşımında
servis katmanı bir veritabanı arayüzü üzerinden çalışır; amaç servisleri sahte veritabanıyla test edebilmektir.
Bu projede testler bilinçli olarak gerçek PostgreSQL üzerinde (Testcontainers) koşar ve servisler PostgreSQL'e özgü
özellikler kullanır (`SELECT … FOR UPDATE` satır kilidi). Arayüz fayda getirmeden bir katman daha eklerdi.

## KK-002 — Servisler `Actor` alır, `Result` döndürür

- **`Actor`** = işlemi yapan kullanıcı + kurumu (+ bayrak devleti kapsamı). Servis, kullanıcının tarayıcıdan mı,
  XML içe aktarımdan mı, yoksa kullanıcı adına çalışan bir yapay zekâ ajanından mı geldiğini bilmez; hepsi aynı
  yetki kurallarına tabidir. **Ajan, adına çalıştığı kullanıcının yapamayacağı hiçbir şeyi yapamaz.**
- **`Result<T>`** = değer ya da `Error` (`NotFound`, `Forbidden`, `Conflict`, `Invalid`). Servis "HTTP 409" demez,
  "durum izin vermiyor" der; HTTP koduna `Api/Hosting/ResultHttp.cs` karar verir. Beklenen başarısızlıklar için
  istisna fırlatılmaz.
- **Görünmeyen kayıt "bulunamadı"dır** (403 değil 404): kaydın varlığı bile sızdırılmaz.

## KK-003 — Servisin dış dünyaya ihtiyacı port (arayüz) üzerinden

Servis katmanı e-posta, mesaj panosu gibi Api'deki altyapıyı doğrudan çağırmaz; ihtiyacını bir arayüzle tanımlar,
Api uygular (`Application/Reports/Ports.cs`):

| Port | Uygulama | Durum |
|---|---|---|
| `IReportNotifier` | `Api/Services/ReportNotifier.cs` | Kalıcı. Outbox geldiğinde onunla değiştirilecek. |
| ~~`IReportContent`~~ | — | Kaldırıldı: yıllık kayıt okuma kodu servis katmanına taşındı, `ReportContent` artık doğrudan `Application/Reports`'ta. |

## KK-004 — Yetki kuralları tek yerde, testle korunur

Bir kaydı kimin görebildiği kuralı tek yerde yaşar (ör. raporlar için `Application/Reports/ReportAccess.cs`).
`MrvTr.Tests/AuthorizationMatrixTests.cs` bütün uç noktaları uygulamanın yönlendirme tablosundan okuyup başka şirket,
atanmamış doğrulayıcı ve idare adına dener; yeni bir uç nokta kendiliğinden kapsanır. Bir yetki kontrolü düşerse
test kırmızıya döner.

## Geçiş durumu (servis katmanına taşıma)

| Alan | Durum |
|---|---|
| Emisyon raporu durum geçişi | ✅ `ReportTransitionService` |
| Emisyon raporu görünürlük / ilişki kuralları | ✅ `ReportAccess` (controller'daki eski metotlar buraya yönlenir) |
| Emisyon raporu okuma (liste, detay, belge, sürüm) | ✅ `ReportQueries`; yanıtlar tipli (`ReportViews.cs`), alanları `ApiContractTests` sabitler |
| Emisyon raporunun geri kalanı (komutlar, tablolar, bulgular, ICB, VR) | ✅ ReportCommands, ReportTables, ReportFindings, ReportIcb, ReportVerification |
| İzleme planı + XML içe aktarım | ✅ `MonitoringPlanService` (bayrak kapsamının ikinci kopyası silindi; yanıtlar henüz anonim nesne, alanları `ApiContractTests` sabitler) |
| Yıllık emisyon kaydının biçimi ve okunması | ✅ `Application/Annual/AnnualRecord.cs` (biçim `AnnualRecordFormatTests` ile korunur) |
| Filo, yıllık emisyon uç noktaları | ✅ `FleetService` |
| Ortaklık, yapılandırma, şirketler, belgeler, akreditasyon, yönetici, bayrak devletleri, mesajlar, gemi sorgusu, hesaplama | ✅ ilgili servisler (`Application/Partnerships`, `Configuration`, `Administration`, `Fleet`, `Emissions`) |
| Giriş / çıkış, kayıt, parola kurtarma, sağlık, genel bilgi | **Bilinçli olarak Api'de**: oturum çerezi ve istek adresiyle (aktivasyon / sıfırlama bağlantısı) çalışırlar, iş verisi taşımazlar |

**Sıra hataları düzeltildi:** şirket güncelleme ve MP bölüm kaydetme artık önce kayıt sahipliğini, sonra girdiyi denetler. Veri sızmıyor, ama doğru sıra
önce "bu kayıt senin mi?", sonra "girdi doğru mu?".

## KK-005 — Veritabanında JSON olarak saklanan biçimler servis katmanında tanımlanır

Yıllık emisyon kaydı (`AnnualEmission.Payload`) veritabanında JSON olarak durur. Biçimini tanımlayan tipler eskiden
`FleetController`'ın içindeydi: resmî verinin biçimi bir HTTP controller'ında tanımlanmıştı. Artık
`Application/Annual/AnnualRecord.cs`'te. **Bu tiplerde bir alanın adını değiştirmek mevcut kayıtları okunamaz yapar;**
`AnnualRecordFormatTests` alan adlarını sabitler. Ad değişikliği ancak bir veri göçüyle yapılır. (Uzun vadede resmî ve
sorgulanan alanlar JSON'dan tablo sütunlarına taşınacak; gemi künyesi taşındı: KK-011.)

## KK-006 — Altyapı ve paylaşılan servisler

- E-posta gönderici `Infrastructure/Email`: HTTP bilmez (isteğin dili başlık değeri olarak gelir).
- Mesaj panosu ve bildirimciler `Application`'da; bildirim portları (`IReportNotifier`, `IPlanNotifier`) outbox için yerinde.
- Servis HTTP'yi bilmeden özel yanıtları ifade eder: `CreatedAt` (201), `Nothing` (204), `FileDownload` (dosya), `IncomingFile` (yükleme); `Api/Hosting/ResultHttp.cs` çevirir.
- Yanıt gövdeleri rapor modülünde tipli kayıtlar, diğer modüllerde henüz anonim nesne; alanları `ApiContractTests` sabitler. Tipli kayıtlara geçiş, OpenAPI dokümanıyla birlikte yapılacak.

## KK-007 — E-posta kuyruğu (outbox)

- Bildirim e-postaları (rapor / plan durumu, ortaklık, duyuru…) gönderim anında SMTP'ye gitmez; `OutgoingEmails` tablosuna
  yazılır. Yazma, işlemi yapan veritabanı işleminin içindedir: işlem geri alınırsa e-posta da gitmez, tamamlanırsa kaybolmaz.
- `EmailDispatcher` (arka plan işçisi) birkaç saniyede bir kuyruğu gönderir; geçici SMTP hatasında 1, 2, 4 … en çok 60 dk
  arayla yeniden dener (10 deneme). Birden fazla sunucuda aynı e-posta iki kez gitmez (`FOR UPDATE SKIP LOCKED`).
- **Kullanıcının o an beklediği** e-postalar (kayıt aktivasyonu, yöneticinin başlattığı parola sıfırlama) `SendNowAsync` ile
  hemen gönderilir; gönderilemezse kullanıcıya hemen söylenir (B11).
- **"Parolamı / kullanıcı adımı unuttum" bilinçli olarak kuyruktadır:** anında gönderilseydi yanıt süresi, girilen adresin
  sistemde kayıtlı olup olmadığını sızdırırdı.

## KK-008 — Belge yükleme güvenliği

- Tür beyaz listesi (`Application/Configuration/DocumentRules.cs`): PDF, PNG / JPEG / GIF, Word, Excel, OpenDocument, CSV,
  metin, XML. HTML, SVG, betik ve çalıştırılabilir dosyalar yüklenemez.
- Tür içerikten de doğrulanır (ilk baytlar): adı `.pdf` olan bir HTML reddedilir. İçerik türünü sunucu belirler.
- İndirme her zaman ek (attachment) olarak ve `nosniff` ile: tarayıcı belgeyi sayfa olarak çalıştırmaz.
- Virüs taraması: `Security:ClamAv:Host` (ve `Port`, 3310) tanımlıysa her dosya ClamAV ile taranır; tarayıcıya
  ulaşılamazsa dosya kabul edilmez (503). **Canlı kurulumda bir clamd servisi önerilir.**
- Belgelerin nerede durduğu: KK-013.

## KK-009 — Genel denetim izi

- Veritabanına yazılan her değişiklik, aynı kayıt işleminde `AuditEntries` tablosuna yazılır (`MrvTrDbContext.SaveChanges`
  → `Infrastructure/Persistence/Audit.cs`): kim (kullanıcı), ne zaman, hangi istek (takip numarası), hangi kayıt, hangi alan,
  eski ve yeni değer. Tek yerde olduğu için hiçbir serviste unutulamaz.
- Parola özeti, güvenlik damgası, belirteçler **asla yazılmaz** ("***"; yalnız değiştiği bilinir). Büyük içerik (belge
  baytları, 2000 karakterden uzun metin / JSON) boyut + SHA-256 olarak tutulur: değiştiği ve neye değiştiği kanıtlanır,
  içerik iz tablosunu şişirmez.
- Denetlenmeyen tablolar: denetim izinin kendisi, şifreleme anahtarları, e-posta kuyruğu, zamanlanmış bildirim kayıtları,
  mesaj panosu.
- **Sınır:** toplu güncelleme / silme (`ExecuteUpdate`, `ExecuteDelete`) ve ham SQL değişiklik izleyicisinden geçmez.
  Bunlardan iş açısından önemli olanlar açıkça kaydedilir (emisyon raporu silme). Yeni bir toplu işlem eklenirken bu kural
  hatırlanmalı.
- Sorgu: `GET api/admin/audit?entityType=&entityId=&userId=&requestId=&from=&to=` — yalnız sistem yöneticisi.

## KK-010 — Sürümlü mevzuat parametreleri (rejim profilleri)

- Sistemde geçerlilik tarihli, iki aşamalı onaylı **rejim profilleri** vardır (`RegimeProfile`: kural sürümü, yöntem sürümü,
  faktör kaynağı, GWP değerleri). Her hesap kaydı (`CalculationRecord`) kullandığı profile ve girdinin değişmez kopyasına
  (`InputSnapshot`, SHA-256) bağlanır.
- **Düzeltilen tutarsızlık:** hesap kaydı profile bağlanıyor ama GWP değerleri koddaki sabitlerden geliyordu; profil seçimi
  de seferin değil bugünün tarihine göre yapılıyordu. Artık profil **seferin varış tarihine** göre seçilir ve hesap o profilin
  GWP değerleriyle yapılır: kayıttaki profil ile sonuç her zaman tutarlıdır. Sefer bütün profillerden eskiyse sistemin ilk
  profili uygulanır.
- **Bilinçli tercih:** yakıt emisyon faktörleri, metan kayması ve ETS kademe oranları **kodda** kalır (hesap motoru testleriyle
  korunur, kod incelemesinden geçer); hangi kod sürümüyle hesaplandığı profilin `MethodVersion` alanında kayıtlıdır. Bu değerler
  değişirse yeni kod sürümü + yeni profil yayımlanır; geçmiş hesap kayıtları kendi sonuçlarını korur.
- Yıllık emisyon kaydı (FleetService.Annual) da aynı kuralla hesaplanır: kaydın dönem bitişinde geçerli onaylı profilin GWP değerleri.

## KK-011 — Gemi künyesi tablo sütunlarında

- Gemi künyesi (THETIS "Ship" penceresi: tonaj, dedveyt, buz sınıfı, teknik verimlilik, gemi sahibi …) eskiden `Ships`
  tablosunda tek bir JSON metniydi (`ParticularsJson`). Sunucu içini bilmiyordu: tonaj yerine "yaklaşık 5000" yazılabiliyor,
  "5000 GT üstü gemiler" gibi kapsam sorguları yazılamıyordu.
- Artık her alan kendi sütununda (`GrossTonnage`, `Deadweight`, `IceClass`, `TechnicalEfficiencyType/Value`, `Owner*` …).
  Sunucu doğrular: sayılar 0 ile 10 000 000 arası, verimlilik türü EIV / EEDI / EEXI, uzunluklar arayüz sınırlarında.
- **API biçimi değişmedi:** yanıtlardaki `particulars` metni `Application/Fleet/ShipParticulars.cs`'te sütunlardan aynı biçimle
  üretilir (sayılar sondaki sıfırlar olmadan; gemi sayfası ↔ izleme planı karşılaştırması bozulmasın). Arayüz değişmedi.
- **Göç (`ShipParticularsColumns`):** sütunlar eklenir, eski JSON'dan doldurulur, sonra JSON sütunu kaldırılır. Hiçbir değer
  kaybolmaz: sayıya çevrilemeyen tonaj / dedveyt / verimlilik değeri ile tanınmayan verimlilik metni "Other characteristics"e
  not düşülür (`Gross tonnage: yaklaşık 5000`); eski "EEXI 4.2" biçimindeki metin tür + değere ayrıştırılır. Geri alma
  (`Down`) JSON'u sütunlardan yeniden kurar (PostgreSQL 13+). İleri ve geri göç, eski biçimde veri yüklenmiş veritabanında denendi.

## KK-012 — API sözleşmesi depoda, testle korunur

- Arayüz yeniden tasarlanacak (v1) ve aynı sunucuyu kullanacak. Yeni arayüzü yazan ekip için sözleşme
  **`docs/api/openapi.json`** (OpenAPI 3.1): bütün uç noktalar, istek gövdeleri, oturum (çerez), hata biçimi
  (`{ message, recorded?, requestId? }`), olası hata kodları (401 / 403 / 404 / 409 / 412 / 422 / 429 / 500), eşzamanlı
  düzenleme (`ETag` / `If-Match`). Geliştirme ortamında canlı hali `/openapi/v1.json`.
- Belge koddan üretilir (`Api/Hosting/ApiDocumentation.cs`); hata yanıtları uç noktanın özniteliklerinden (oturum, istek sınırı,
  sürümlü kayıt) çıkarılır, elle yazılmaz.
- **İki test:** `ApiDocumentationTests` çalışan API'nin belgesini depodaki kopyayla karşılaştırır: sözleşme değişip kopya
  güncellenmezse düşer. `ResponseShapeTests` her rol için her okuma uç noktasının yanıtındaki bütün alan yollarını ve türlerini
  (`Tests/Snapshots/response-shapes.json`) karşılaştırır: anonim nesneden tipli yanıta geçişte ya da bir yeniden adlandırmada
  arayüzün okuduğu biçim sessizce değişemez. Bilinçli değişiklikte ikisi de `UPDATE_API_SNAPSHOT=1` ile yenilenir ve fark
  arayüz ekibine bildirilir.
- **Tipli yanıtlar:** servis `Result<T>` döndürür, eylem `ActionResult<T>` (`this.Typed(actors, …)`); şema koddan çıkar.
  Tipli olanlar: oturum (giriş, parola değişikliği, `/api/auth/me`), filo listesi, seferler, izleme planı listesi ve ayrıntısı,
  emisyon raporu listesi ve ayrıntısı, mesaj panosu. Geçişte `ResponseShapeTests` hiçbir alanın değişmediğini doğruladı.
- **Sınır:** kalan işlemlerde başarılı yanıtın şeması henüz yok (anonim nesne); biçimleri yine de `response-shapes.json`'da
  rol rol yazılıdır. Rol başına farklı biçim döndüren uç noktalar (ör. `GET /api/ships`) tiplenirken ayrı tiplere bölünmeli.

## KK-013 — Belge deposu ayardan seçilir, içerik parmak iziyle korunur

- Yüklenen belgelerin içeriği `Storage:Documents:Provider` ile seçilen yerde durur: `Database` (varsayılan; eskisi gibi),
  `FileSystem` (sunucu diski, `Storage:Documents:Path`) ya da `S3` (S3 uyumlu nesne deposu). Hangisinin kullanılacağı
  kurulum yerine göre verilen bir karar olduğu için kodda değil ayardadır.
- Veritabanında her durumda belgenin kaydı ve içeriğin **SHA-256 parmak izi** durur. Her indirmede parmak izi doğrulanır:
  depoda (ya da veritabanında) değiştirilmiş veya kaybolmuş içerik kullanıcıya verilmez, genel hata döner ve loga yazılır
  (`mrvtr.documents.content_failures`). Göç mevcut belgelerin parmak izini hesaplar.
- **Sıra:** yüklemede önce içerik yazılır, sonra kayıt; kayıt yazılamazsa içerik geri silinir. Silmede önce kayıt, sonra içerik.
  Arada kalan (kaydı olmayan) dosyaları saatlik iş siler (1 saatten eski olanları; yüklemesi sürmekte olana dokunmaz). Silinen
  belgenin dosyası depoda kalmaz (KVKK).
- **İşletme komutları:** `--move-documents` veritabanındaki içerikleri yapılandırılmış dış depoya taşır (yarıda kalırsa devam
  eder, parmak izi tutmayanı taşımaz). `--verify-documents` bütün belgeleri okur ve doğrular (geri yükleme provasında da).
- Dış depoya ulaşılamazsa `/api/health/ready` → `document-storage: Degraded` (sistemin geri kalanı çalışır).
- **Geri alma:** içeriği dış depoda olan belge varken göç geri alınmaz (veritabanında boş içerikle kalırlardı).
- **Render (demo):** diski kalıcı değildir; orada `FileSystem` kullanılmaz (`Database` ya da `S3`).
- **S3 uyumluluğu:** ek sağlama toplamları yalnız gerektiğinde gönderilir (MinIO, R2 gibi depolarla uyum). Testler gerçek bir
  S3 API sunucusuna (adobe/s3mock) karşı koşar.
