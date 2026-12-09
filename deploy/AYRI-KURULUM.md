# MRV-TR: main ve harita sürümünü aynı Linux bilgisayara ayrı ayrı kurmak

Bu tarifle aynı Linux bilgisayara iki ayrı MRV-TR kurulur:

| Sürüm | Ne | Klasör | Adres |
|---|---|---|---|
| **main** | asıl sürüm | `/opt/mrvtr-main` | `https://<bilgisayarın Tailscale adı>:8443` |
| **harita** | yeni arayüz + harita | `/opt/mrvtr-harita` | `https://<bilgisayarın Tailscale adı>:10000` |

İkisinin her şeyi ayrıdır: klasörü, veritabanı, kapısı (port), adresi. Biri ötekini bozmaz.
Bilgisayardaki **başka projelere dokunulmaz**: kurulum betiği önce boş kapıları ve başka projeleri denetler; bir şey
çakışırsa hiçbir şeyi değiştirmeden **DURDU** yazar ve durur.

> Önemli: `deploy/KURULUM.md` içindeki `kur.sh` yöntemini bu bilgisayarda **kullanmayın** (o, Tailscale'in 443 kapısını alır;
> bilgisayardaki başka projenin adresi bozulabilir). Bu tarif onun yerine `ayri-kur.sh` kullanır.

---

## 0. Başlamadan önce

Gerekenler:
- Linux bilgisayarın **giriş parolası** (komutlar `sudo` ile çalışır, parola sorar).
- Bilgisayarda **internet** (kod GitHub'dan iner).
- Bilgisayarda **Docker** ve **Tailscale** kurulu ve Tailscale'e bağlı olmalı (aşağıda denetliyoruz).

## 1. Terminal'i açın

- Klavyede **Ctrl + Alt + T** tuşlarına birlikte basın. Siyah ya da mor bir pencere açılır: Terminal.
- Açılmazsa: sol üstteki **Etkinlikler / Activities**'e tıklayın, `Terminal` yazın, çıkan simgeye tıklayın.

Komutları bu sayfadan kopyalayıp Terminal'e yapıştıracaksınız:
- Kopyalamak: komut kutusunun sağ üstündeki **kopyala** simgesine tıklayın.
- Terminal'e yapıştırmak: **Ctrl + Shift + V** (Terminal'de sadece Ctrl + V çalışmaz) ya da sağ tık → **Yapıştır / Paste**.
- Sonra **Enter**'a basın.

Parola sorarsa (`[sudo] password for ...`): bilgisayarın giriş parolasını yazın. **Yazarken ekranda hiçbir şey görünmez**,
bu normaldir. Yazıp Enter'a basın.

## 2. Gerekenler kurulu mu?

Şu dört komutu **tek tek** yapıştırıp Enter'a basın:

```
docker --version
```
```
docker compose version
```
```
git --version
```
```
tailscale status
```

Ne görmelisiniz:
- `docker --version` → `Docker version 2...` gibi bir satır.
- `docker compose version` → `Docker Compose version v2...` gibi bir satır.
- `git --version` → `git version 2...` gibi bir satır.
- `tailscale status` → bir liste; ilk satırda bu bilgisayarın adı ve `100.` ile başlayan bir numara.

Tailscale'i biraz daha denetleyin (bu iki komut da hiçbir şeyi değiştirmez):

```
tailscale version
```
```
tailscale status --json | grep -A1 CertDomains
```

- `tailscale version` → ilk satırdaki sayı **1.52 ya da daha büyük** olmalı (ör. `1.76.1`). Daha küçükse durun, yazın
  (eski sürümde yönlendirme komutu farklıdır).
- `CertDomains` komutu → altında bu bilgisayarın adı görünmeli (ör. `"bilgisayar-adi.xxxx.ts.net"`). Bu, Tailscale'de
  **https sertifikalarının açık** olduğunu gösterir. Hiçbir şey yazmazsa: Tailscale yönetim sayfasında
  (https://login.tailscale.com/admin/dns) **HTTPS Certificates → Enable** yapılmalı. (Bilgisayardaki başka proje zaten
  Tailscale https adresiyle açılıyorsa bu açıktır.)

Sorun varsa:
- **git** için "command not found / komut bulunamadı" yazarsa şunu çalıştırın, bitince devam edin:
  ```
  sudo apt-get update && sudo apt-get install -y git curl
  ```
- **docker** ya da **docker compose** yoksa, ya da **tailscale** "Logged out / bağlı değil" derse: **durun**, ekranın
  fotoğrafını çekip yazın (bunların kurulumu bu tarifin dışında).

## 3. Kurulum dosyalarını indirin

```
sudo git clone --branch arayuz-harita https://github.com/snsevval/mrv-tr.git /opt/mrvtr-harita
```

- Birkaç satır yazar ve biter.
- **"already exists and is not an empty directory"** (zaten var) yazarsa: bu klasörü daha önce bu tarifle indirdiyseniz sorun
  değil, sonraki adıma geçin (betik onu kendisi günceller). Emin değilseniz **hiçbir şeyi silmeyin**, fotoğraf çekip yazın.

## 4. Bilgisayarda ne var? Boş kapıları denetleyin (hiçbir şeyi değiştirmez)

```
sudo sh /opt/mrvtr-harita/deploy/ayri-kur.sh durum
```

Ekrana beş bölüm yazılır. Bakmanız gerekenler:

1. **"Tailscale https yönlendirmeleri"** bölümü: burada bilgisayardaki başka projelerin adresleri görünür.
   - Satırlardan birinin adresi **`:8443`** ile bitiyorsa → main için 8443 dolu demektir (aşağıda 5. adımdaki
     "8443 doluysa" komutunu kullanın).
   - Satırlardan birinin adresi **`:10000`** ile bitiyorsa → harita için 10000 dolu demektir (6. adımdaki
     "10000 doluysa" komutunu kullanın).
   - Sonu kapı numarasız adres (ör. `https://bilgisayar.xxxx.ts.net`) 443'tür; ona dokunulmaz, sorun değil.
2. En alttaki satır: **"Yeni bir kopya için seçilecek ilk boş uygulama kapısı: 8091"** gibi. Uygulama kapısını betik
   kendisi seçer; bir şey yapmanız gerekmez. Betik bu bilgisayarda dolu olan kapıları atlar: bir programın dinlediği kapılar, çalışan **ve
   durdurulmuş** Docker konteynerlerinin kapıları, öbür MRV-TR kopyasının kapısı. Dolu bir kapının üstüne kurmaz.
3. "Docker projeleri" ve "Konteynerler" bölümleri bilgisayardaki diğer projeleri gösterir. **Onlara dokunulmayacak.**

Emin olamazsanız bu ekranın fotoğrafını çekip gönderin.

## 5. main sürümünü kurun

```
sudo sh /opt/mrvtr-harita/deploy/ayri-kur.sh main
```

- **5-15 dakika** sürebilir, ekrandan çok yazı akar. Pencereyi kapatmayın, bilgisayarı kapatmayın, bekleyin.
- Yolda "Not: bu daldaki .dockerignore ... düzeltildi" yazarsa normaldir.
- Başarılıysa sonunda şuna benzer satırlar görürsünüz:
  ```
  == Hazır: https://bilgisayar-adi.xxxx.ts.net:8443
  Klasör: /opt/mrvtr-main   Docker projesi: mrvtr-main   Uygulama kapısı: 8091   Tailscale kapısı: 8443
  ```
- **`== Hazır:` satırındaki adresi bir yere not edin.** Bu main sürümünün adresidir.

**8443 doluysa** (4. adımda gördüyseniz ya da betik "Tailscale'in 8443 kapısı başka bir yere yönlendirilmiş" deyip durduysa),
onun yerine bunu çalıştırın (adresin sonu :8444 olur):
```
sudo HTTPS_KAPI=8444 sh /opt/mrvtr-harita/deploy/ayri-kur.sh main
```

## 6. harita sürümünü kurun

```
sudo sh /opt/mrvtr-harita/deploy/ayri-kur.sh harita
```

- Yine **5-15 dakika** sürebilir.
- Başarılıysa sonunda:
  ```
  == Hazır: https://bilgisayar-adi.xxxx.ts.net:10000
  Klasör: /opt/mrvtr-harita   Docker projesi: mrvtr-harita   Uygulama kapısı: 8092   Tailscale kapısı: 10000
  ```
- **Bu adresi de not edin.** Bu harita sürümünün adresidir.

**10000 doluysa**, onun yerine (adresin sonu :10001 olur):
```
sudo HTTPS_KAPI=10001 sh /opt/mrvtr-harita/deploy/ayri-kur.sh harita
```

## 7. Tarayıcıda açın

1. **Tailscale'e bağlı** herhangi bir bilgisayarda (bu Linux bilgisayar da olur) tarayıcıyı açın (Firefox, Chrome).
2. Not ettiğiniz adresi adres çubuğuna yazın:
   - main: sonu **:8443** olan adres
   - harita: sonu **:10000** olan adres
3. Örnek hesaplarla giriş:
   - Kullanıcı: **sirket** (ya da `dogrulayici`, `idare`, `sistem`)
   - Parola: **Deneme!123**
4. **İkisini aynı anda açacaksanız birini gizli pencerede açın** (Chrome / Firefox: **Ctrl + Shift + N** ya da
   **Ctrl + Shift + P**). İki sürüm aynı bilgisayar adını kullanır; aynı pencerede birine girmek öbüründen çıkarır.

## Bir şey ters giderse

- **`DURDU:`** yazarsa: korkmayın, betik **hiçbir şeyi bozmadan** durmuştur. Satırın devamı nedenini yazar.
  Fotoğrafını çekip gönderin.
- **`UYARI: Tailscale yönlendirmesi kurulamadı`** yazarsa: sistem kuruldu ve çalışıyor, sadece dışarıdan adresle
  açılmıyor. En olası nedenler: Tailscale'de https sertifikaları kapalı ya da Tailscale sürümü eski (2. adım).
  Fotoğrafını çekip gönderin.
- **Adres başka bilgisayardan açılmıyorsa:** o bilgisayarda Tailscale uygulaması açık ve aynı hesaba (tailnet'e) bağlı
  olmalı. Tailscale'de erişim kuralları (ACL) özel ayarlandıysa 8443 ve 10000 kapılarına izin verilmeli.
- **`ayri-kur.sh: No such file`** (dosya yok) yazarsa: önce şunu, sonra aynı komutu yeniden çalıştırın:
  ```
  sudo git -C /opt/mrvtr-harita pull
  ```
- Kırmızı yazılar, `error` ya da beklemediğiniz bir şey görürseniz: ekranın fotoğrafını çekip gönderin.

## Yapmayın

- `kur.sh` çalıştırmayın (443'ü alır, başka projenin adresini bozabilir).
- `/opt/mrvtr-main` ve `/opt/mrvtr-harita` klasörlerini silmeyin.
- `docker compose down -v` yazmayın (veritabanını siler).
- Bilgisayardaki diğer projelerin klasörlerine ve kapılarına dokunmayın.

## İleride güncellemek

GitHub'a yeni değişiklik gelince aynı iki komutu yeniden çalıştırın. Kapılar, adresler ve veriler aynı kalır:
```
sudo sh /opt/mrvtr-harita/deploy/ayri-kur.sh main
```
```
sudo sh /opt/mrvtr-harita/deploy/ayri-kur.sh harita
```
(5. ya da 6. adımda `HTTPS_KAPI=...` ile kurduysanız güncellerken de aynı şekilde yazın.)
