#!/bin/sh
# MRV-TR kurulum, ayar değişikliği ve güncelleme sonrası yeniden başlatma.
# Kullanım:  cd /opt/mrv-tr/deploy && sudo sh kur.sh
# Ne yapar: .env yoksa oluşturur (veritabanı parolası rastgele), adresi Tailscale'den bulur ya da sorar,
# uygulamayı derleyip başlatır, açılmasını bekler, Tailscale https yönlendirmesini kurar.
set -eu
cd "$(dirname "$0")"

say() { printf '\n== %s\n' "$*"; }
fail() { printf '\nHATA: %s\n' "$*" >&2; exit 1; }

command -v docker >/dev/null 2>&1 || fail "Docker kurulu değil (KURULUM.md, 2. adım)."
docker compose version >/dev/null 2>&1 || fail "'docker compose' çalışmıyor (KURULUM.md, 2. adım)."
command -v curl >/dev/null 2>&1 || fail "curl kurulu değil: sudo apt-get install -y curl"

get() { sed -n "s/^$1=//p" .env | tail -n 1 | tr -d '\r'; }
put() { sed -i "s|^$1=.*|$1=$2|" .env; }

if [ ! -f .env ]; then
  cp .env.example .env
  chmod 600 .env
  put DB_PASSWORD "$(head -c 24 /dev/urandom | od -An -tx1 | tr -d ' \n')"
  say ".env oluşturuldu; veritabanı parolası rastgele üretildi."
fi
[ -n "$(get DB_PASSWORD)" ] || fail ".env içinde DB_PASSWORD boş."

url="$(get PUBLIC_URL)"
if [ -z "$url" ]; then
  if command -v tailscale >/dev/null 2>&1; then
    name="$(tailscale status --json 2>/dev/null | sed -n 's/^ *"DNSName": *"\([^"]*\)".*/\1/p' | head -n 1 | sed 's/\.$//')"
    [ -n "$name" ] && url="https://$name"
  fi
  if [ -n "$url" ]; then
    say "Sistemin adresi Tailscale'den bulundu: $url"
  else
    printf 'Sistemin adresini yazın (örnek https://mrv-sunucu.tail1234.ts.net): '
    read -r url
  fi
fi
url="${url%/}"
case "$url" in https://?*) ;; *) fail "Adres https:// ile başlamalı: '$url'" ;; esac
put PUBLIC_URL "$url"

# ortam: örnek verili kurulum Demo ortamında çalışır (Production ortamı örnek hesap oluşturmaz)
if [ "$(get DEMO_DATA)" = "true" ]; then environment=Demo; else environment=Production; fi
if grep -q '^APP_ENVIRONMENT=' .env; then put APP_ENVIRONMENT "$environment"; else echo "APP_ENVIRONMENT=$environment" >> .env; fi

port="$(get APP_PORT)"; port="${port:-8080}"

say "Uygulama hazırlanıyor ve başlatılıyor (ilk kurulumda 5-15 dakika sürebilir)..."
docker compose up -d --build

say "Uygulamanın açılması bekleniyor..."
i=0
until curl -fsS "http://127.0.0.1:$port/api/public/info" >/dev/null 2>&1; do
  i=$((i + 1))
  if [ "$i" -gt 90 ]; then
    docker compose logs --tail 60 app
    fail "Uygulama 3 dakikada açılmadı. Yukarıdaki kayıtlara bakın (KURULUM.md, Sorun çözme)."
  fi
  sleep 2
done

if command -v tailscale >/dev/null 2>&1; then
  say "Tailscale https yönlendirmesi kuruluyor..."
  tailscale serve --bg "$port" || printf '\nUYARI: Tailscale yönlendirmesi kurulamadı (KURULUM.md, 4. adım).\n'
else
  printf '\nUYARI: Tailscale bulunamadı; sistem yalnız bu makineden açılır (KURULUM.md, 3. adım).\n'
fi

say "MRV-TR çalışıyor: $url"
if [ "$(get DEMO_DATA)" = "true" ]; then
  echo "Örnek hesaplar: sirket, digersirket, dogrulayici, idare, sistem  (parola: Deneme!123)"
fi
echo "Tailscale'e bağlı bir bilgisayarda bu adresi tarayıcıda açın."
