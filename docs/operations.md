# MRV-TR işletme kılavuzu

Sistemi sunucuya kuracak ve çalışır tutacak kişi için: kurulum, yapılandırma, izleme, yedekleme, olay anında ne yapılacağı.

---

## 1. Kurulum

**Veritabanı:** PostgreSQL 13 veya üstü (geliştirme ve testler 17 ile çalışır).

### Gereken ortam değişkenleri

| Değişken | Zorunlu | Açıklama |
|---|---|---|
| `ConnectionStrings__Default` | **Evet** | PostgreSQL bağlantısı. Genel ayar dosyasında yok; tanımlı değilse uygulama açılmaz. Geliştirme parolasıyla canlıda açılmaz |
| `ASPNETCORE_ENVIRONMENT` | **Evet** | Canlıda `Production`. Demo sunucusunda `Demo` (canlıda demo verisi oluşturulmaz) |
| `App__PublicUrl` | **Evet** | Sistemin dışarıdan erişilen adresi (ör. `https://mrv.ornek.gov.tr`). E-postalardaki aktivasyon / sıfırlama bağlantıları buna göre üretilir |
| `AllowedHosts` | **Evet** | Sistemin yanıt vereceği alan adı (ör. `mrv.ornek.gov.tr`). `*` olursa açılışta uyarı yazılır |
| `Hosting__ExternalHttps` | Vekil sunucu varsa | Önde TLS'i karşılayan nginx / yük dengeleyici varsa `true`. Yoksa istek sınırlama herkesi tek adres sayar |
| `Email__Smtp__Host`, `__Port`, `__User`, `__Password`, `__From`, `__EnableSsl` | **Evet** | E-posta sunucusu. Tanımlı değilse e-posta gitmez, aktivasyon e-postası "gönderilemedi" der |
| `App__SupportEmail` | Önerilir | E-postalarda gösterilen destek adresi |
| `Storage__Documents__Provider` | Önerilir | Belgelerin içeriği nerede: `Database` (varsayılan), `FileSystem` ya da `S3`. Belge hacmi büyüyecekse `FileSystem` / `S3` (bölüm 4) |
| `Storage__Documents__Path` | FileSystem ise | Belge klasörü: **mutlak yol, kalıcı disk** (ör. `/var/lib/mrvtr/documents`) |
| `Storage__Documents__S3__ServiceUrl`, `__Bucket`, `__AccessKey`, `__SecretKey`, `__Region`, `__Prefix` | S3 ise | S3 uyumlu depo. Kova önceden oluşturulmalı; `Prefix` varsayılanı `documents/` |
| `Security__ClamAv__Host`, `__Port` | **Önerilir** | Yüklenen belgelerin virüs taraması (clamd, 3310). Tanımlıyken clamd'ye ulaşılamazsa belge kabul edilmez |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Önerilir | Ölçüm / iz toplayıcısı (ör. `http://otel-collector:4317`). Tanımlı değilse gözlemlenebilirlik kapalı |
| `Database__MigrateOnStartup` | Hayır | `true`: açılışta göçleri uygular (tek sunucuda kabul edilebilir). Önerilen: ayrı göç adımı (aşağıda) |
| `Jobs__Enabled`, `Jobs__IntervalMinutes` | Hayır | Zamanlanmış işler (varsayılan: açık, 60 dk) |
| `Email__Outbox__PollSeconds` | Hayır | E-posta kuyruğu tarama aralığı (varsayılan 5 sn) |
| `RateLimiting__loginPerMinute`, `RateLimiting__sensitivePerMinute` | Hayır | İstemci adresi başına dakikalık sınır (varsayılan 20 / 5) |
| `App__AuthorityCountry` | Hayır | Yetkili idarenin ülkesi (varsayılan Türkiye) |
| `Bootstrap__Username`, `__Email`, `__OrganizationName`, `__Password` | İlk kurulumda | Boş veritabanında ilk şirket hesabı. Kurulumdan sonra kaldırın |

### Yayın adımları

```bash
# 1. İmaj
docker build -t mrv-tr:<sürüm> .

# 2. Veritabanı göçü (uygulamadan AYRI adım; birden fazla sunucu aynı anda göç uygulamaya çalışmaz)
docker run --rm --env-file mrv-tr.env mrv-tr:<sürüm> --migrate

# 3. Uygulama
docker run -d --env-file mrv-tr.env -p 8080:8080 mrv-tr:<sürüm>

# 4. Doğrulama
curl -f https://mrv.ornek.gov.tr/api/health/ready   # {"status":"Healthy","checks":{"database":"Healthy","email-outbox":"Healthy","document-storage":"Healthy"}}
```

Yeni bir sürüme geçmeden önce **yedek alın** (bölüm 4). Göç geri alınamaz bir değişiklik içeriyorsa sürüm notunda yazar.

---

## 2. Sağlık ve izleme

| Adres | Anlamı | Kim kullanır |
|---|---|---|
| `/api/health/live` | Süreç ayakta mı | Konteyner yöneticisi: yanıt yoksa yeniden başlatır |
| `/api/health/ready` | Veritabanı dahil istek almaya hazır mı. `Degraded` = çalışıyor ama dikkat (ör. e-posta kuyruğu birikti) | Yük dengeleyici: `Unhealthy` ise trafik göndermez |

**Önerilen alarmlar** (OpenTelemetry toplayıcısı → ör. Prometheus / Grafana):

| Durum | Ölçüm | Neden |
|---|---|---|
| Sunucu hataları arttı | `http.server.request.duration` içinde 5xx oranı > %1 (5 dk) | Bir şey kırıldı |
| Sistem yavaşladı | `http.server.request.duration` p95 > 2 sn | Veritabanı ya da yük sorunu |
| Giriş saldırısı şüphesi | `mrvtr.login.failures` 5 dakikada > 100 | Parola tahmini |
| E-posta gitmiyor | `mrvtr.emails.failed` artıyor ya da `mrvtr.emails.pending` > 100; `/api/health/ready` → `email-outbox: Degraded` | SMTP sorunu |
| Hazır değil | `/api/health/ready` ≠ 200 | Veritabanına ulaşılamıyor |

---

## 3. Olay kılavuzu

**Kullanıcı "hata aldım, kod: 3f9c1a2b7d04" dedi.** Bu, isteğin takip numarasıdır.
1. Loglarda arayın: her satır numarayı taşır (`[14:02:11 ERR] 3f9c1a2b7d04 ...`).
2. O istekte veritabanında ne değiştiyse: `GET /api/admin/audit?requestId=3f9c1a2b7d04` (sistem yöneticisi).

**E-postalar gitmiyor.**
1. `/api/health/ready` → `email-outbox` durumu ve `pending`, `failedPermanently` sayıları.
2. Son hata: `SELECT "To", "Subject", "Attempts", "LastError" FROM "OutgoingEmails" WHERE "SentAt" IS NULL ORDER BY "CreatedAt" DESC LIMIT 20;`
3. SMTP düzelince bekleyenler kendiliğinden gider. 10 denemede gidemeyenleri yeniden denemek için:
   `UPDATE "OutgoingEmails" SET "Attempts" = 0, "NextAttemptAt" = now() WHERE "SentAt" IS NULL;`

**Belge indirilemiyor ("beklenmeyen hata").** Loglarda `Document … content missing` (dosya yok) ya da `content integrity`
(dosya değiştirilmiş / bozulmuş). Bütün belgeleri denetlemek için: `docker run --rm --env-file mrv-tr.env mrv-tr:<sürüm> --verify-documents`
(sorunlu belgeleri listeler, sorun varsa çıkış kodu 1). Kayıp / bozuk dosya yedekten geri konur.

**"Bu kaydı kim değiştirdi?"** `GET /api/admin/audit?entityType=EmissionReport&entityId=<kimlik>`: kim, ne zaman, hangi istekle, hangi alan, eski ve yeni değer.

**Şüpheli giriş denemeleri.** İstek sınırlama aynı adresten dakikada 20 denemeye izin verir; Identity 5 hatalı denemede hesabı 5 dakika kilitler (ASP.NET Identity varsayılanı). Saldırı sürüyorsa kaynak adresi vekil sunucu / güvenlik duvarında engelleyin.

**Kullanıcı "kayıt siz düzenlerken değişti" diyor.** Hata değil: aynı kaydı başka biri değiştirmiş, sistem üzerine yazmayı engelledi. Sayfayı yenileyip değişikliği yeniden yapması yeterli.

---

## 4. Yedekleme ve geri yükleme

### Önce karar verilmesi gerekenler (müşteriyle)

| Soru | Neden önemli |
|---|---|
| **RPO:** En fazla ne kadarlık veri kaybı kabul edilir? | Günlük yedek → en kötü durumda 24 saatlik kayıp. Daha azı isteniyorsa PostgreSQL WAL arşivleme / zamana geri dönüş (PITR) gerekir |
| **RTO:** Sistem en fazla ne kadar kapalı kalabilir? | Geri yükleme provası gerçek süreyi ölçer (aşağıda) |
| Yedekler nerede, kim erişir, ne kadar saklanır? | Yedek kişisel veri içerir (KVKK): şifreli ve erişimi kısıtlı bir yerde olmalı, sunucuyla aynı yerde olmamalı |

### Günlük yedek

```bash
DATABASE_URL=postgres://kullanici:parola@db:5432/mrvtr BACKUP_DIR=/yedek RETENTION_DAYS=30 tools/ops/db-backup.sh
```

Tutarlı bir anlık görüntü (`pg_dump`, özel biçim) + SHA-256 + tablo satır sayıları üretir; saklama süresi dolanları siler.
cron ile her gece çalıştırın ve yedeği **başka bir sunucuya / depolamaya** kopyalayın.

### Belgeler veritabanının dışındaysa (FileSystem / S3)

Veritabanı yedeği belgelerin içeriğini **kapsamaz**; belge deposu ayrıca yedeklenir:

- **FileSystem:** veritabanı yedeğinden SONRA belge klasörünün kopyası (ör. `rsync -a /var/lib/mrvtr/documents/ yedek-sunucu:/yedek/belgeler/$(date +%F)/`).
  Dosyalar yazıldıktan sonra değişmez; silinmeyen her dosya yedekte kalır.
- **S3:** kovada sürümleme (versioning) açık olmalı ve başka bir bölgeye / depoya çoğaltılmalı.
- Geri yüklemeden sonra: `--verify-documents` bütün belgelerin okunabildiğini ve parmak izlerinin tuttuğunu doğrular.

**Veritabanından dış depoya geçiş** (bir kez): yedek alın → ayarları `FileSystem` / `S3` yapın → `--move-documents` (belge belge
taşır, yarıda kalırsa yeniden çalıştırın) → `--verify-documents`.

### Aylık geri yükleme provası

Geri yüklenmemiş yedek, yedek sayılmaz.

```bash
createdb mrvtr_drill
DRILL_DATABASE_URL=postgres://kullanici:parola@db:5432/mrvtr_drill BACKUP_DIR=/yedek tools/ops/db-restore-drill.sh
```

En son yedeği **boş bir prova veritabanına** yükler, bütünlüğünü ve satır sayılarını doğrular, süreyi raporlar. Güvenlik için
prova veritabanının adında `drill` geçmeyen bir hedefe yüklemeyi reddeder: canlı veritabanının üzerine yazılamaz.

---

## 5. Canlıya çıkmadan önce kontrol listesi

- [ ] Bölüm 1'deki zorunlu değişkenler tanımlı; `ASPNETCORE_ENVIRONMENT=Production`
- [ ] Veritabanı parolası güçlü ve yalnız uygulamada; veritabanı internete açık değil
- [ ] HTTPS sertifikası geçerli; `Hosting__ExternalHttps` doğru
- [ ] SMTP denendi: bir kayıt aktivasyon e-postası gerçekten ulaştı
- [ ] ClamAV (clamd) çalışıyor; EICAR test dosyası yüklemesi reddediliyor
- [ ] Belge deposu seçildi; FileSystem ise yol kalıcı diskte, S3 ise sürümleme açık; `--verify-documents` temiz
- [ ] OpenTelemetry toplayıcısı bağlı, bölüm 2'deki alarmlar kurulu
- [ ] Gece yedeği çalışıyor, yedek başka yere kopyalanıyor, bir geri yükleme provası başarılı
- [ ] `Bootstrap__*` değişkenleri ilk kurulumdan sonra kaldırıldı
- [ ] Bağımsız sızma testi yapıldı (OWASP ASVS)
