# MRV-TR sunucu kurulumu (Linux + Tailscale)

Bu belge MRV-TR'yi kendi Linux sunucunuza kurmayı adım adım anlatır. Komutları sunucunun terminaline
kopyalayıp yapıştırmanız yeterli. Her adımın sonunda ne görmeniz gerektiği yazıyor.

**Nasıl çalışır?** MRV-TR iki parçadan oluşur: uygulama ve veritabanı. İkisi de sunucuda Docker içinde çalışır.
Sistem internete açılmaz. Yalnız sizin Tailscale ağınıza bağlı cihazlar `https://<sunucu-adı>.<ağ-adı>.ts.net`
adresinden girer. Güvenli bağlantı (https) sertifikasını Tailscale verir.

## 1. Gerekenler

- Ubuntu 22.04 / 24.04 ya da Debian 12 çalışan bir sunucu, en az 2 işlemci çekirdeği, 4 GB bellek, 20 GB boş disk
- Sunucuda `sudo` yetkisi olan bir kullanıcı
- Kurulum sırasında sunucunun internete çıkabilmesi (program parçaları indirilir)
- Tailscale hesabında yönetici yetkisi (4. adımda bir ayarı açmak için)

## 2. Docker

Kurulu mu, bakın:

```sh
sudo docker compose version
```

`Docker Compose version v2...` gibi bir satır görürseniz bu adımı atlayın. Hata alırsanız kurun:

```sh
sudo apt-get update && sudo apt-get install -y curl git
curl -fsSL https://get.docker.com | sudo sh
```

Bitince yukarıdaki `sudo docker compose version` komutu sürüm numarası göstermelidir.

## 3. Tailscale

Sunucu zaten Tailscale'e bağlı mı, bakın:

```sh
tailscale status
```

İlk satırda sunucunun kendi adını ve `100.` ile başlayan bir adres görürseniz bu adımı atlayın. Değilse kurun:

```sh
curl -fsSL https://tailscale.com/install.sh | sh
sudo tailscale up
```

`sudo tailscale up` bir bağlantı adresi yazar. O adresi kendi bilgisayarınızda açıp Tailscale hesabınızla giriş yapın.

## 4. Tailscale'de https'i açın (bir kez)

1. Tarayıcıda <https://login.tailscale.com/admin/dns> sayfasını açın.
2. **MagicDNS** açık değilse **Enable MagicDNS** düğmesine basın.
3. Aynı sayfada **HTTPS Certificates** bölümünde **Enable HTTPS** düğmesine basın ve onaylayın.

Not: Tailscale bu sırada, makine adlarının herkese açık sertifika kayıtlarında görüneceğini söyler. Bu normaldir.
Yalnız ad görünür. Sisteme yine yalnız sizin ağınızdaki cihazlar girebilir.

## 5. MRV-TR'yi indirin

```sh
sudo git clone --branch v0.1 https://github.com/snsevval/mrv-tr.git /opt/mrv-tr
```

`v0.1` kurulacak sürümün adıdır. Sunucu GitHub'a erişemiyorsa kodu zip olarak getirip `/opt/mrv-tr` klasörüne açın.

## 6. Kurun

```sh
cd /opt/mrv-tr/deploy
sudo sh kur.sh
```

Betik sırayla şunları yapar:

- Ayar dosyası `.env`'i oluşturur ve veritabanı parolasını rastgele üretir.
- Sistemin adresini Tailscale'den bulur. Bulamazsa sizden ister.
- Uygulamayı hazırlayıp başlatır. İlk seferde **5-15 dakika** sürer. Ekrana çok satır akması normaldir.
- Uygulamanın açılmasını bekler ve Tailscale https yönlendirmesini kurar.

Sonunda şunu görmelisiniz:

```
== MRV-TR çalışıyor: https://<sunucu-adı>.<ağ-adı>.ts.net
Örnek hesaplar: sirket, digersirket, dogrulayici, idare, sistem  (parola: Deneme!123)
```

## 7. Deneyin

1. Tailscale'e bağlı bir bilgisayarda (Tailscale uygulaması açık olmalı) yukarıdaki adresi tarayıcıda açın.
2. Giriş ekranında örneğin `sirket` / `Deneme!123` ile girin.
3. Sağ üstteki TR / EN düğmeleriyle dili değiştirin ve sol alttaki **Rehber** düğmesini deneyin.

İlk açılışta tarayıcı birkaç saniye bekleyebilir, çünkü Tailscale o sırada sertifikayı alır. Hata görürseniz bir dakika sonra sayfayı yenileyin.

## 8. Her gece yedek

Bir kez elle deneyin:

```sh
sudo sh /opt/mrv-tr/deploy/yedek-al.sh
```

`yedek alındı: /opt/mrv-tr/deploy/yedekler/mrvtr-....dump` satırını görmelisiniz. Sonra her gece 02:30'da
otomatik yedek için:

```sh
sudo crontab -e
```

Açılan dosyanın en altına şu satırı ekleyip kaydedin. `nano` açıldıysa `Ctrl+O`, `Enter`, `Ctrl+X` ile kaydedip çıkın.

```
30 2 * * * sh /opt/mrv-tr/deploy/yedek-al.sh >> /opt/mrv-tr/deploy/yedekler/yedek.log 2>&1
```

Yedekler `/opt/mrv-tr/deploy/yedekler/` klasöründe tutulur ve 30 günden eskileri silinir. Sunucu bozulursa yedekler
de gider. Bu yüzden ara sıra başka bir yere de kopyalayın. Yedekler kişisel veri içerir (KVKK), güvenli bir yerde saklayın.

**Yedekten dönmek** için aşağıdaki komutu çalıştırın. Şu anki veriler silinir. Betik önce onay ister ve dönmeden önce bir yedek daha alır.

```sh
sudo sh /opt/mrv-tr/deploy/yedekten-don.sh /opt/mrv-tr/deploy/yedekler/mrvtr-2026-12-08-023000.dump
```

Dosya adındaki sayılar yedeğin alındığı tarih ve saattir (yıl-ay-gün-saat dakika saniye). Var olan yedekleri
`ls /opt/mrv-tr/deploy/yedekler/` ile görürsünüz.

## 9. Sık kullanılan komutlar

Komutları `/opt/mrv-tr/deploy` klasöründe çalıştırın (`cd /opt/mrv-tr/deploy`).

| Ne için | Komut |
|---|---|
| Çalışıyor mu? | `sudo docker compose ps` |
| Son kayıtlar (hata ararken) | `sudo docker compose logs --tail 100 app` |
| Yeniden başlat | `sudo docker compose restart app` |
| Durdur / başlat | `sudo docker compose stop` / `sudo docker compose start` |
| Ayar değiştirdikten sonra | `sudo nano .env` ile değiştirin, sonra `sudo sh kur.sh` |
| Tailscale yönlendirmesi | `tailscale serve status` |

Sunucu yeniden başlarsa MRV-TR de kendiliğinden açılır. Bir şey yapmanız gerekmez.

**Yeni sürüme geçmek** (örneğin `v0.2`):

```sh
cd /opt/mrv-tr
sudo sh deploy/yedek-al.sh
sudo git fetch --tags
sudo git checkout v0.2
sudo sh deploy/kur.sh
```

Veriler korunur. Veritabanında gereken değişiklikleri uygulama açılırken kendisi yapar.

## 10. E-posta (isteğe bağlı)

Yeni kullanıcı etkinleştirme ve parola sıfırlama e-postaları için bir SMTP hesabı gerekir. Bu bilgileri şirketinizin
e-posta sağlayıcısından ya da Brevo gibi bir servisten alırsınız. `sudo nano .env` ile `SMTP_...` satırlarını ve
`SUPPORT_EMAIL`'i doldurup `sudo sh kur.sh` çalıştırın. Parolada `$` işareti varsa değeri tek tırnak içine yazın,
örneğin `SMTP_PASSWORD='ab$cd'`. E-posta ayarlanmazsa sistemin geri kalanı yine çalışır, yalnız e-posta gönderilmez.

## 11. Sorun çözme

| Belirti | Ne yapmalı |
|---|---|
| `port is already allocated` | 8080'i başka bir program kullanıyor. `.env` içinde `APP_PORT=8081` yazıp `sudo sh kur.sh` çalıştırın. |
| Adres tarayıcıda hiç açılmıyor | Bilgisayarınızda Tailscale bağlı mı, kontrol edin. Sunucuda `tailscale serve status` çalıştırın. 4. adımdaki https ayarı açık mı, bakın. |
| `502 Bad Gateway` | Uygulama çalışmıyor demektir. `sudo docker compose ps` ve `sudo docker compose logs --tail 100 app` çıktılarına bakın. |
| Giriş yapınca tekrar giriş ekranına dönüyor | Sistem yalnız `https://....ts.net` adresinden açılır. IP adresiyle girmeyin. |
| Kurulum `Killed` ya da bellek hatasıyla durdu | Sunucunun belleği az. Takas alanı ekleyip tekrar deneyin: `sudo fallocate -l 4G /swapfile && sudo chmod 600 /swapfile && sudo mkswap /swapfile && sudo swapon /swapfile` |
| `Uygulama 3 dakikada açılmadı` | Ekranda görünen kayıtlara bakın. `.env` içindeki `DB_PASSWORD` ilk kurulumdan sonra değiştirildiyse eski hâline döndürün. |

## Güvenlik notları

- Örnek hesapların parolası (`Deneme!123`) herkesçe bilinir. Bu yüzden sistemi yalnız Tailscale ağında kullanın.
  **Tailscale Funnel** ile ya da başka bir yolla internete açmayın.
- `.env` dosyası veritabanı ve e-posta parolalarını içerir. Kimseyle paylaşmayın.
- Bu kurulum tanıtım içindir. Gerçek verilerle kullanıma geçiş ayrıca planlanır: örnek veriler olmadan, yalnız
  size ait yönetici hesaplarıyla temiz bir kurulum yapılır. `DEMO_DATA=false` tek başına yetmez, çünkü o zaman giriş
  yapacak hiçbir hesap oluşmaz.
