# MRV-TR sunucu kurulumu

Bu bilgisayara **iki ayrı sistem** kurulacak:

- **main** → adresin sonu **:8443**
- **harita** → adresin sonu **:10000**

İkisi birbirine ve bilgisayardaki **başka projelere dokunmaz**. Kurulum dolu bir kapıya ya da başka bir projeye denk
gelirse **hiçbir şeyi değiştirmeden durur** ve ekrana `DURDU:` yazar.

---

## Komut nasıl yapıştırılır

1. **Terminal'i aç:** klavyede **Ctrl + Alt + T**.
2. Bu sayfada komut kutusunun sağındaki **kopyala** simgesine tıkla.
3. Terminal'e yapıştır: **Ctrl + Shift + V**. Sonra **Enter**.
4. Parola sorarsa bilgisayarın **giriş parolasını** yaz. Yazarken ekranda bir şey görünmez, bu normal. **Enter**.

---

## 1. Kontrol

```
docker --version; docker compose version; git --version; tailscale version
```

Dört ayrı satırda **sürüm numarası** görmelisin (ör. `Docker version 27...`, `git version 2...`, `1.76.1`).

- `git` için "command not found" yazarsa şunu çalıştır, sonra devam et:
  ```
  sudo apt-get install -y git curl
  ```
- `docker` ya da `tailscale` için "command not found" yazarsa: **dur**, fotoğraf çekip gönder.

---

## 2. İndir

```
sudo git clone --branch arayuz-harita https://github.com/snsevval/mrv-tr.git /opt/mrvtr-harita
```

- Birkaç satır yazıp biter.
- **"already exists"** yazarsa: bu adımı daha önce yaptıysan sorun yok, **3. adıma geç**.

---

## 3. Kapılar boş mu? (hiçbir şeyi değiştirmez)

```
sudo sh /opt/mrvtr-harita/deploy/ayri-kur.sh durum
```

Ekranda **"Tailscale https yönlendirmeleri"** başlığının altına bak:

| Orada şu varsa | Anlamı |
|---|---|
| sonu **`:8443`** ile biten bir satır | main için 8443 **DOLU** → 4. adımda **DOLUYSA** komutunu kullan |
| sonu **`:10000`** ile biten bir satır | harita için 10000 **DOLU** → 5. adımda **DOLUYSA** komutunu kullan |
| ikisi de yok | ikisi de **BOŞ** → 4. ve 5. adımda **BOŞSA** komutlarını kullan |

Uygulamanın kendi kapısı (8091, 8092...) için **hiçbir şey yapma**. Betik o bilgisayarda boş olanı kendisi seçer; dolu
olanları (çalışan ya da durmuş başka projeler dahil) atlar.

---

## 4. main'i kur

**8443 BOŞSA:**
```
sudo sh /opt/mrvtr-harita/deploy/ayri-kur.sh main
```

**8443 DOLUYSA** (adresin sonu :8444 olur):
```
sudo HTTPS_KAPI=8444 sh /opt/mrvtr-harita/deploy/ayri-kur.sh main
```

- **5-15 dakika** sürer, ekrandan çok yazı akar. **Pencereyi kapatma, bekle.**
- Bitince en altta şuna benzer bir satır çıkar. **Adresi not et:**
  ```
  == Hazır: https://bilgisayar-adi.xxxx.ts.net:8443
  ```

---

## 5. harita'yı kur

**10000 BOŞSA:**
```
sudo sh /opt/mrvtr-harita/deploy/ayri-kur.sh harita
```

**10000 DOLUYSA** (adresin sonu :10001 olur):
```
sudo HTTPS_KAPI=10001 sh /opt/mrvtr-harita/deploy/ayri-kur.sh harita
```

- Yine **5-15 dakika**. Bitince:
  ```
  == Hazır: https://bilgisayar-adi.xxxx.ts.net:10000
  ```
- **Bu adresi de not et.**

---

## 6. Tarayıcıda aç

1. Tailscale'e bağlı bir bilgisayarda tarayıcıyı aç, not ettiğin adresi yaz.
2. Kullanıcı: **sirket** — Parola: **Deneme!123**
3. İkisini aynı anda açacaksan birini **gizli pencerede** aç (**Ctrl + Shift + N**). Yoksa birine girince öbüründen çıkar.

---

## 7. Telefondan / Tailscale'i olmayan cihazlardan açmak (isteğe bağlı)

Normalde adresler yalnız **Tailscale'e bağlı** cihazlarda açılır. Tailscale'i olmayan cihazlarda (ör. telefon) da açılsın
istiyorsan adresi **herkese açık** yap. Şu üç komutu sırayla çalıştır:

```
sudo git -C /opt/mrvtr-harita pull
```
```
sudo HERKESE_ACIK=1 sh /opt/mrvtr-harita/deploy/ayri-kur.sh main
```
```
sudo HERKESE_ACIK=1 sh /opt/mrvtr-harita/deploy/ayri-kur.sh harita
```

- Birkaç dakika sürer. Adresler **aynı kalır**; artık her cihazdan açılır.
- İlk seferde ekrana `https://login.tailscale.com/f/funnel?...` gibi bir bağlantı çıkıp beklerse: o bağlantıyı Tailscale
  hesabıyla giriş yapılmış bir tarayıcıda aç, **izin ver**. Komut kendiliğinden devam eder.
- Bir kez açınca, sonraki güncellemelerde de açık kalır.
- Yalnız sonu **:8443** ve **:10000** olan adresler herkese açılabilir (Tailscale kuralı). DOLUYSA komutuyla 8444 / 10001
  kullandıysan bu adım DURDU der; fotoğraf çekip gönder.

> **Dikkat:** Herkese açık adres **internetteki herkese** açıktır. Örnek hesapların parolası (`Deneme!123`) herkesçe
> bilinen bir paroladır; adresi bulan biri bu hesaplarla girebilir. Bu kurulumlara **gerçek veri koyma**.

---

## Ekranda şu çıkarsa

| Ekranda | Ne yapacaksın |
|---|---|
| `DURDU: Tailscale'in 8443 kapısı ...` | 4. adımdaki **DOLUYSA** komutunu çalıştır. O da DURDU derse `8444` yerine `8445` yaz. |
| `DURDU: Tailscale'in 10000 kapısı ...` | 5. adımdaki **DOLUYSA** komutunu çalıştır. O da DURDU derse `10001` yerine `10002` yaz. |
| `DURDU:` ile başlayan **başka** bir şey | Hiçbir şey bozulmadı. **Fotoğraf çek, gönder.** |
| `UYARI: Tailscale yönlendirmesi kurulamadı` | Sistem kuruldu ama adresten açılmıyor. **Fotoğraf çek, gönder.** |
| `No such file` | Önce `sudo git -C /opt/mrvtr-harita pull` yaz, sonra aynı komutu tekrar çalıştır. |
| Adres tarayıcıda açılmıyor | O bilgisayarda Tailscale uygulaması açık ve bağlı mı bak. Değilse **fotoğraf çek, gönder.** |
| Kırmızı yazı, `error`, anlamadığın bir şey | **Fotoğraf çek, gönder.** |

---

## Yapma

- `kur.sh` **çalıştırma** (başka projenin adresini bozabilir).
- `/opt/mrvtr-main` ve `/opt/mrvtr-harita` klasörlerini **silme**.
- `docker compose down -v` **yazma** (veritabanını siler).

---

## Sonra güncellemek

GitHub'a yeni bir şey gelince 4. ve 5. adımdaki komutun **aynısını** tekrar çalıştır. Adres ve veriler aynı kalır.
(DOLUYSA komutuyla kurduysan güncellerken de onu kullan.)
