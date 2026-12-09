# MRV-TR sunucu kurulumu

Bu tarifle sunucu bilgisayara **iki ayrı sistem** kurulur ya da (daha önce kurduysan) **güncellenir**:

| Sistem | Adresin sonu |
|---|---|
| **main** | **:8443** |
| **harita** | **:10000** |

- Adresler **her cihazdan** açılır: bilgisayar, telefon. Cihazda Tailscale olması gerekmez.
- Kurulum bilgisayardaki **başka projelere dokunmaz**. Bir şey çakışırsa hiçbir şeyi değiştirmeden durur, ekrana
  `DURDU:` yazar.

> **Dikkat:** Adresler internetteki herkese açıktır. Örnek hesapların parolası (`Deneme!123`) herkesçe bilinir.
> Bu sistemlere **gerçek veri koyma**.

---

## Komut nasıl çalıştırılır

1. Sunucu bilgisayarda **Terminal**'i aç: klavyede **Ctrl + Alt + T**.
2. Bu sayfada komut kutusunun sağındaki **kopyala** simgesine tıkla.
3. Terminal'e yapıştır: **Ctrl + Shift + V**. Sonra **Enter**.
4. Parola sorarsa bilgisayarın **giriş parolasını** yaz (yazarken görünmez, normal). **Enter**.

Her adımda **bir komut** var. Sırayla git.

---

## Adım 1 — Kontrol

```
docker --version; docker compose version; git --version; tailscale version
```

Dört satırda **sürüm numarası** görmelisin (ör. `Docker version 27.3.1`, `git version 2.43.0`, `1.76.1`).

- `git` için "command not found" yazarsa: `sudo apt-get install -y git curl` yaz, sonra Adım 1'i tekrarla.
- `docker` ya da `tailscale` için "command not found" yazarsa: **dur**, fotoğraf çekip gönder.

---

## Adım 2 — Kurulum dosyalarını indir ya da güncelle

```
if [ -d /opt/mrvtr-harita/.git ]; then sudo git -C /opt/mrvtr-harita pull; else sudo git clone --branch arayuz-harita https://github.com/snsevval/mrv-tr.git /opt/mrvtr-harita; fi
```

İlk kez kuruyorsan indirir, daha önce kurduysan günceller. Birkaç satır yazıp biter.

---

## Adım 3 — Kapılar uygun mu? (hiçbir şeyi değiştirmez)

```
sudo sh /opt/mrvtr-harita/deploy/ayri-kur.sh durum
```

Çok yazı akar. **Sadece en alttaki `ÖZET` bölümüne bak.** İki satır vardır, biri main, biri harita için:

| ÖZET satırında | Ne yapacaksın |
|---|---|
| `BOŞ → kurabilirsiniz` | Devam et. |
| `zaten bu kurulumun → sorun yok` | Devam et (daha önceki kurulumun, güncellenecek). |
| `BAŞKA BİR ŞEY KULLANIYOR → KURMAYIN` | **Dur.** Ekranın fotoğrafını çekip gönder. |
| `Tailscale bulunamadı` | **Dur.** Fotoğraf çekip gönder. |

### ÖZET "8443 ... BAŞKA BİR ŞEY KULLANIYOR" derse

8443'teki şey bizim eski denememizden kalmış olabilir. Şunu çalıştır (hiçbir şeyi değiştirmez):

```
sudo tailscale serve status | grep -A1 ':8443'
```

İki satır çıkar. İkinci satırın **sonundaki sayıya** bak:

- **8091 ile 8199 arasındaysa** (ör. 8091): bizim eski denememiz. Kaldırmak için şunu çalıştır, sonra Adım 3'ü tekrarla:
  ```
  sudo tailscale serve --https=8443 off
  ```
- **Başka bir sayıysa** (ör. 3000, 8080): başka bir projenin. **Dokunma**, sayıyı yazıp gönder.

İki satırda da "kurabilirsiniz" ya da "sorun yok" yazıyorsa devam et.

**Daha önce kurduysan ve baştan temiz kurmak istiyorsan** şunu çalıştır. Yalnız bu iki MRV-TR kopyasını (main, harita) ve
onların örnek verilerini siler; adresler aynı kalır, bilgisayardaki başka projelere dokunmaz. İlk kez kuruyorsan bu adımı
atla (çalıştırırsan "No such file or directory" yazar, sorun değil):

```
cd /opt/mrvtr-main/deploy && sudo docker compose -p mrvtr-main down -v; cd /opt/mrvtr-harita/deploy && sudo docker compose -p mrvtr-harita down -v; cd
```

Sonra Adım 4'e geç.

---

## Adım 4 — main'i kur

```
sudo HERKESE_ACIK=1 sh /opt/mrvtr-harita/deploy/ayri-kur.sh main
```

- **5-15 dakika** sürebilir. Ekrandan çok yazı akar. **Pencereyi kapatma, bekle.**
- Ekrana `https://login.tailscale.com/f/funnel?...` gibi bir bağlantı çıkıp beklerse: o bağlantıyı Tailscale hesabınla
  giriş yapılmış bir tarayıcıda aç, **izin ver**. Komut kendiliğinden devam eder. (Yalnız ilk seferde çıkar.)
- Bitince en altta şunlar yazar. **Adresi not et:**
  ```
  == Hazır: https://bilgisayar-adi.xxxx.ts.net:8443
  Herkese açık: Tailscale'i olmayan cihazlar (telefon vb.) da bu adresi açabilir.
  ```

---

## Adım 5 — harita'yı kur

```
sudo HERKESE_ACIK=1 sh /opt/mrvtr-harita/deploy/ayri-kur.sh harita
```

- Yine **5-15 dakika**. Bitince:
  ```
  == Hazır: https://bilgisayar-adi.xxxx.ts.net:10000
  Herkese açık: Tailscale'i olmayan cihazlar (telefon vb.) da bu adresi açabilir.
  ```
- **Bu adresi de not et.**

---

## Adım 6 — Aç ve dene

1. Telefonda ya da herhangi bir bilgisayarda tarayıcıya not ettiğin adresi yaz.
2. Kullanıcı: **sirket** — Parola: **Deneme!123**
   (diğer örnek hesaplar: `dogrulayici`, `idare`, `sistem` — parola aynı)
3. İki sistemi aynı tarayıcıda aynı anda açacaksan birini **gizli pencerede** aç. Yoksa birine girince öbüründen çıkar.

---

## Ekranda şu çıkarsa

| Ekranda | Ne yapacaksın |
|---|---|
| `DURDU: ...` | Hiçbir şey bozulmadı. **Fotoğraf çek, gönder.** |
| `UYARI: Tailscale herkese açık adresi (Funnel) kurulamadı` | Sistem kuruldu ama telefondan açılmaz. **Fotoğraf çek, gönder.** |
| `No such file` | Adım 2'yi tekrar çalıştır, sonra kaldığın adımı tekrarla. |
| Adres telefonda açılmıyor | Birkaç dakika bekle, sayfayı yenile. Yine açılmazsa **fotoğraf çek, gönder.** |
| Kırmızı yazı, `error`, anlamadığın bir şey | **Fotoğraf çek, gönder.** |

---

## Yapma

- `kur.sh` **çalıştırma**.
- `/opt/mrvtr-main` ve `/opt/mrvtr-harita` klasörlerini **silme**.
- `docker compose down -v` **yazma** (veritabanını siler).

---

## Sonra güncellemek

GitHub'a yeni bir şey gelince **Adım 2, 4 ve 5**'i tekrar çalıştır. Adresler ve veriler aynı kalır.
