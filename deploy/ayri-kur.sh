#!/bin/sh
# MRV-TR: aynı makineye birden çok kopyayı (main ve arayuz-harita) birbirine ve makinedeki başka projelere
# dokunmadan kurar ya da günceller.
#
# Kullanım (Linux sunucuda, terminalde):
#   sudo sh ayri-kur.sh durum    Makinede ne var: Docker projeleri, dolu kapılar, Tailscale yönlendirmeleri.
#                                Hiçbir şeyi değiştirmez.
#   sudo sh ayri-kur.sh main     main dalını /opt/mrvtr-main klasörüne kurar ya da günceller.
#                                Adres: https://<makine adı>:8443
#   sudo sh ayri-kur.sh harita   arayuz-harita dalını /opt/mrvtr-harita klasörüne kurar ya da günceller.
#                                Adres: https://<makine adı>:10000
#   sudo HERKESE_ACIK=1 sh ayri-kur.sh main|harita
#                                Adresi herkese açar (Tailscale Funnel): Tailscale'i olmayan cihazlar (telefon) da açar.
#                                Bir kez açınca güncellemelerde açık kalır.
#
# Her kopyanın ayrı klasörü, ayrı Docker proje adı (mrvtr-main / mrvtr-harita), ayrı imajı, ayrı veritabanı,
# ayrı uygulama kapısı (8091'den başlayarak ilk boş kapı) ve ayrı Tailscale https kapısı vardır.
# Betik Tailscale'in 443 kapısına ve başka projelere hiç dokunmaz. Klasör, proje adı, kapı ya da Tailscale
# kapısı başka bir şeye aitse hiçbir şey yapmadan durur ve nedenini yazar.
# Bu klasörlerde kur.sh ÇALIŞTIRMAYIN (kur.sh Tailscale'in 443 kapısını alır); güncellemek için yine bu betik.
set -eu

REPO="${REPO:-https://github.com/snsevval/mrv-tr.git}"
KOK="${KOK:-/opt}"
ILK_KAPI=8091
SON_KAPI=8199

say() { printf '\n== %s\n' "$*"; }
fail() { printf '\nDURDU: %s\n' "$*" >&2; exit 1; }
kullanim() { sed -n '2,16p' "$0" | sed 's/^# \{0,1\}//'; }

case "${1:-}" in
  main)   AD=main;   DAL=main;          HTTPS_KAPI="${HTTPS_KAPI:-8443}" ;;
  harita) AD=harita; DAL=arayuz-harita; HTTPS_KAPI="${HTTPS_KAPI:-10000}" ;;
  durum)  AD= ;;
  *) kullanim; exit 1 ;;
esac

command -v docker >/dev/null 2>&1 || fail "Docker kurulu değil."
docker compose version >/dev/null 2>&1 || fail "'docker compose' çalışmıyor."
docker info >/dev/null 2>&1 || fail "Docker'a erişilemiyor. Komutu sudo ile çalıştırın."
command -v git >/dev/null 2>&1 || fail "git kurulu değil: sudo apt-get install -y git"
command -v curl >/dev/null 2>&1 || fail "curl kurulu değil: sudo apt-get install -y curl"
TS=0; command -v tailscale >/dev/null 2>&1 && TS=1

# --- yardımcılar ---
# Docker konteynerlerinin ayarlı kapıları: çalışan ve DURDURULMUŞ konteynerler (durmuş bir proje yeniden başlayınca kapısını ister)
docker_kapilari() {
  ids="$(docker ps -aq "$@")"
  [ -n "$ids" ] || return 0
  # shellcheck disable=SC2086
  docker inspect -f '{{range $p, $b := .HostConfig.PortBindings}}{{range $b}}{{.HostPort}} {{end}}{{end}}' $ids 2>/dev/null | tr ' ' '\n' | grep -v '^$' || true
}
# kapı dolu mu: bu makinede bir program dinliyor, bir Docker konteyneri (çalışan ya da durmuş) kullanıyor
kapi_dolu() {
  { command -v ss >/dev/null 2>&1 && ss -ltn 2>/dev/null | awk 'NR > 1 { print $4 }' | grep -Eq "[:.]$1\$"; } ||
    docker ps --format '{{.Ports}}' | tr ',' '\n' | grep -Eq "[:.]$1->" ||
    docker_kapilari | grep -qx "$1"
}
# kapıyı bu kopyanın kendi konteyneri mi kullanıyor (güncellemede kendi kapısı dolu görünür)
kapi_bizim() {
  docker_kapilari --filter "label=com.docker.compose.project=$PROJE" | grep -qx "$1"
}
# kapı başka bir MRV-TR kopyasının ayar dosyasında yazılı mı (durdurulmuş olsa bile ona ayrılmış)
kapi_ayrilmis() {
  for f in "$KOK"/mrvtr-*/deploy/.env; do
    [ -f "$f" ] || continue
    [ "$f" = "$DIR/deploy/.env" ] && continue
    sed -n 's/^APP_PORT=//p' "$f" | tr -d '\r' | grep -qx "$1" && return 0
  done
  return 1
}
ts_ad() {
  [ "$TS" = 1 ] || return 0
  tailscale status --json 2>/dev/null | sed -n 's/^ *"DNSName": *"\([^"]*\)".*/\1/p' | head -n 1 | sed 's/\.$//'
}
# Tailscale https kapısının şu an nereye yönlendirildiği (boşsa kullanılmıyor)
ts_hedef() {
  tailscale serve status 2>/dev/null | awk -v u="https://$1:$2" '
    index($0, u " ") == 1 || $0 == u { f = 1; next }
    f && /proxy/ { print $NF; exit }
    f && /^https?:/ { exit }'
}
ts_kapi_tanimli() { tailscale serve status --json 2>/dev/null | grep -Eq "\"$1\" *: *\{"; }

if [ -z "$AD" ]; then
  say "Docker projeleri (ad, durum, ayar dosyası)"
  docker compose ls -a
  say "Konteynerler ve yayımladıkları kapılar"
  docker ps -a --format 'table {{.Names}}\t{{.Ports}}\t{{.Status}}'
  say "Bu makinede dinlenen kapılar"
  if command -v ss >/dev/null 2>&1; then ss -ltnp 2>/dev/null || ss -ltn; else echo "(ss komutu yok)"; fi
  say "Tailscale https yönlendirmeleri"
  if [ "$TS" = 1 ]; then tailscale serve status 2>/dev/null || echo "(yönlendirme yok)"; else echo "(Tailscale kurulu değil)"; fi
  say "MRV-TR kopya klasörleri ($KOK/mrvtr-*)"
  ls -d "$KOK"/mrvtr-* 2>/dev/null || echo "(yok)"
  PROJE=-; DIR=-; p=$ILK_KAPI
  while [ "$p" -le "$SON_KAPI" ] && { kapi_dolu "$p" || kapi_ayrilmis "$p"; }; do p=$((p + 1)); done
  say "Yeni bir kopya için seçilecek ilk boş uygulama kapısı: $p"

  # karar özeti: her kopyanın Tailscale kapısı boş mu, zaten bu kurulumun mu, başka bir şeyin mi
  AD_TS="$(ts_ad)"
  say "ÖZET (buna bakın)"
  sorun=0
  for ad in main harita; do
    case "$ad" in main) k=8443 ;; harita) k=10000 ;; esac
    ap=""; envf="$KOK/mrvtr-$ad/deploy/.env"
    [ -f "$envf" ] && ap="$(sed -n 's/^APP_PORT=//p' "$envf" | tail -n 1 | tr -d '\r')"
    h=""; [ "$TS" = 1 ] && [ -n "$AD_TS" ] && h="$(ts_hedef "$AD_TS" "$k")"
    if [ "$TS" != 1 ] || [ -z "$AD_TS" ]; then
      echo "  $ad (kapı $k): Tailscale bulunamadı ya da bağlı değil  → KURMAYIN, fotoğraf gönderin"; sorun=1
    elif [ -z "$h" ] && ! ts_kapi_tanimli "$k"; then
      echo "  $ad (kapı $k): BOŞ  → kurabilirsiniz"
    elif [ -n "$ap" ] && [ "$h" = "http://127.0.0.1:$ap" ]; then
      echo "  $ad (kapı $k): zaten bu kurulumun (mrvtr-$ad)  → sorun yok, kurabilirsiniz (güncellenir)"
    else
      echo "  $ad (kapı $k): BAŞKA BİR ŞEY KULLANIYOR (${h:-başka bir yönlendirme})  → KURMAYIN, fotoğraf gönderin"; sorun=1
    fi
  done
  [ "$sorun" = 0 ] && echo "  Uygulama kapısı: kurulum boş olanı kendisi seçer, bir şey yapmanız gerekmez."
  exit 0
fi

DIR="$KOK/mrvtr-$AD"
PROJE="mrvtr-$AD"
IMAJ="mrvtr-$AD-app:local"
G="git -c safe.directory=$DIR -C $DIR"

say "Kopya: $AD  (dal: $DAL, klasör: $DIR, Docker projesi: $PROJE, Tailscale kapısı: $HTTPS_KAPI)"

# 1) Docker proje adı başka bir klasörden kurulmuş bir şeye ait olmasın
baska="$(docker ps -a --filter "label=com.docker.compose.project=$PROJE" --format '{{.Label "com.docker.compose.project.working_dir"}}' | sort -u | grep -vx "$DIR/deploy" || true)"
[ -z "$baska" ] || fail "'$PROJE' adlı Docker projesi başka bir klasörden kurulmuş: $baska"

# 2) klasör varsa: bu deponun bu dalı olmalı, elle değiştirilmiş dosya olmamalı (yalnız denetim, değişiklik yok)
if [ -e "$DIR" ]; then
  [ -d "$DIR/.git" ] || fail "$DIR var ama bir MRV-TR kopyası değil (git klasörü yok). Başka bir projeye ait olabilir; dokunulmadı."
  url="$($G remote get-url origin 2>/dev/null || true)"
  [ "$url" = "$REPO" ] || fail "$DIR başka bir depodan indirilmiş ($url). Dokunulmadı."
  dal="$($G rev-parse --abbrev-ref HEAD)"
  [ "$dal" = "$DAL" ] || fail "$DIR içinde '$dal' dalı var, '$DAL' bekleniyordu. Dokunulmadı."
  [ -z "$($G status --porcelain --untracked-files=no)" ] || fail "$DIR içinde elle değiştirilmiş dosyalar var: $($G status --porcelain --untracked-files=no | head -n 5 | tr '\n' ' ')"
fi

# 3) Tailscale https kapısı boş olmalı ya da zaten bu kopyaya yönlendirilmiş olmalı (yalnız denetim, değişiklik yok)
ESKI_KAPI=""
[ -f "$DIR/deploy/.env" ] && ESKI_KAPI="$(sed -n 's/^APP_PORT=//p' "$DIR/deploy/.env" | tail -n 1 | tr -d '\r')"
AD_TS="$(ts_ad)"
if [ -n "$AD_TS" ]; then
  hedef="$(ts_hedef "$AD_TS" "$HTTPS_KAPI")"
  if [ -n "$hedef" ] && { [ -z "$ESKI_KAPI" ] || [ "$hedef" != "http://127.0.0.1:$ESKI_KAPI" ]; }; then
    fail "Tailscale'in $HTTPS_KAPI kapısı başka bir yere yönlendirilmiş ($hedef). Başka bir kapı için: sudo HTTPS_KAPI=<kapı> sh ayri-kur.sh $AD"
  fi
  if [ -z "$hedef" ] && ts_kapi_tanimli "$HTTPS_KAPI"; then
    fail "Tailscale'in $HTTPS_KAPI kapısı başka bir şey için kullanılıyor (sudo tailscale serve status). Başka bir kapı için: sudo HTTPS_KAPI=<kapı> sh ayri-kur.sh $AD"
  fi
fi

# 4) kod: yoksa indir, varsa güncelle
if [ -e "$DIR" ]; then
  say "Güncel kod indiriliyor ($DAL)..."
  $G pull --ff-only origin "$DAL" || fail "Güncel kod indirilemedi (git pull)."
else
  say "Kod indiriliyor: $REPO ($DAL) → $DIR"
  git clone --branch "$DAL" --single-branch "$REPO" "$DIR" || fail "Kod indirilemedi (git clone)."
fi
cd "$DIR/deploy"
grep -qx 'deploy/docker-compose.override.yml' "$DIR/.git/info/exclude" 2>/dev/null || echo 'deploy/docker-compose.override.yml' >> "$DIR/.git/info/exclude"

# derleme dosya listesi: depodaki .dockerignore uygulamaya gömülü liman / ülke listelerini (Persistence/Seed) derlemeye
# almıyorsa (eski sürüm), depodaki dosyaya dokunmadan bu kopyaya özel Dockerfile.dockerignore ile eklenir
if grep -q 'Persistence/Seed' "$DIR/.dockerignore" 2>/dev/null; then
  rm -f "$DIR/Dockerfile.dockerignore"
else
  { cat "$DIR/.dockerignore"; printf '\n# ayri-kur.sh ekledi: uygulamaya gömülü liman ve ülke listeleri\n!src/MrvTr.Infrastructure/Persistence/Seed/**\n'; } > "$DIR/Dockerfile.dockerignore"
  grep -qx 'Dockerfile.dockerignore' "$DIR/.git/info/exclude" || echo 'Dockerfile.dockerignore' >> "$DIR/.git/info/exclude"
  say "Not: bu daldaki .dockerignore liman / ülke listelerini derlemeye almıyor; bu kopya için düzeltildi (depodaki dosyalar değişmedi)."
fi

# 5) bu kopyanın Docker proje adı ve imajı (docker compose bu dosyayı kendiliğinden okur; yedek betikleri de)
cat > docker-compose.override.yml <<EOF
# ayri-kur.sh yazdı: bu kopyanın Docker proje adı ve imajı, aynı makinedeki öbür kopyalardan ayrı. Elle değiştirmeyin.
name: $PROJE
services:
  app:
    image: $IMAJ
EOF

# 6) ayarlar (.env): ilk kurulumda oluşur; sonraki çalıştırmalarda parola ve kapı korunur
get() { sed -n "s/^$1=//p" .env | tail -n 1 | tr -d '\r'; }
put() { if grep -q "^$1=" .env; then sed -i "s|^$1=.*|$1=$2|" .env; else echo "$1=$2" >> .env; fi; }
if [ ! -f .env ]; then
  cp .env.example .env
  chmod 600 .env
  put DB_PASSWORD "$(head -c 24 /dev/urandom | od -An -tx1 | tr -d ' \n')"
  put DEMO_DATA true
  put APP_ENVIRONMENT Demo
  p=$ILK_KAPI
  while [ "$p" -le "$SON_KAPI" ] && { kapi_dolu "$p" || kapi_ayrilmis "$p"; }; do p=$((p + 1)); done
  [ "$p" -le "$SON_KAPI" ] || fail "$ILK_KAPI-$SON_KAPI arasında boş kapı bulunamadı."
  put APP_PORT "$p"
  say ".env oluşturuldu: veritabanı parolası rastgele, uygulama kapısı $p (boş olduğu denetlendi)."
fi
[ -n "$(get DB_PASSWORD)" ] || fail ".env içinde DB_PASSWORD boş."
KAPI="$(get APP_PORT)"
[ -n "$KAPI" ] || fail ".env içinde APP_PORT boş."
if kapi_dolu "$KAPI" && ! kapi_bizim "$KAPI"; then fail "Uygulama kapısı $KAPI başka bir program tarafından kullanılıyor. $DIR/deploy/.env içinde APP_PORT'u boş bir sayıyla değiştirin (sudo sh ayri-kur.sh durum boş kapıyı gösterir)."; fi
kapi_ayrilmis "$KAPI" && fail "Uygulama kapısı $KAPI başka bir MRV-TR kopyasına ayrılmış. $DIR/deploy/.env içinde APP_PORT'u değiştirin."

# adres: Tailscale makine adı ve bu kopyanın https kapısı
if [ -n "$AD_TS" ]; then
  put PUBLIC_URL "https://$AD_TS:$HTTPS_KAPI"
else
  [ -n "$(get PUBLIC_URL)" ] || put PUBLIC_URL "https://localhost:$HTTPS_KAPI"
  printf '\nUYARI: Tailscale makine adı bulunamadı; adres %s olarak yazıldı.\n' "$(get PUBLIC_URL)"
fi

# 7) son denetim: docker compose bu kopyayı gerçekten ayrı adla ve imajla görüyor mu
n="$(docker compose config 2>/dev/null | sed -n 's/^name: //p' | head -n 1)"
[ "$n" = "$PROJE" ] || fail "Docker proje adı '$PROJE' olmalıydı, '$n' görünüyor."
docker compose config 2>/dev/null | grep -q "image: $IMAJ" || fail "Uygulama imajı '$IMAJ' olarak ayarlanamadı."
docker compose config 2>/dev/null | grep -Eq "published: \"?$KAPI\"?" || fail "Uygulama kapısı $KAPI olarak ayarlanamadı."

say "Uygulama hazırlanıyor ve başlatılıyor ($PROJE, kapı $KAPI; ilk kurulumda 5-15 dakika sürebilir)..."
docker compose up -d --build

say "Uygulamanın açılması bekleniyor..."
i=0
until curl -fsS "http://127.0.0.1:$KAPI/api/public/info" >/dev/null 2>&1; do
  i=$((i + 1))
  if [ "$i" -gt 90 ]; then
    docker compose logs --tail 60 app
    fail "Uygulama 3 dakikada açılmadı. Yukarıdaki kayıtlara bakın."
  fi
  sleep 2
done

if [ "$TS" = 1 ] && [ -n "$AD_TS" ]; then
  # herkese açık (Tailscale Funnel): HERKESE_ACIK=1 ile açılır; bu kapıda Funnel zaten açıksa güncellemede açık kalır
  ACIK=0
  [ "${HERKESE_ACIK:-}" = 1 ] && ACIK=1
  tailscale serve status 2>/dev/null | grep -F "https://$AD_TS:$HTTPS_KAPI " | grep -qi "funnel on" && ACIK=1
  if [ "$ACIK" = 1 ]; then
    case "$HTTPS_KAPI" in 8443|10000) ;; *) fail "Herkese açık adres yalnız 8443 ya da 10000 kapısında olur (Tailscale kuralı); bu kopya $HTTPS_KAPI kapısında." ;; esac
    say "Tailscale herkese açık adres (Funnel): $HTTPS_KAPI → 127.0.0.1:$KAPI (443'e dokunulmaz)"
    tailscale funnel --bg --https="$HTTPS_KAPI" "http://127.0.0.1:$KAPI" || printf '\nUYARI: Tailscale herkese açık adresi (Funnel) kurulamadı.\n'
  else
    say "Tailscale https yönlendirmesi: $HTTPS_KAPI → 127.0.0.1:$KAPI (443'e dokunulmaz)"
    tailscale serve --bg --https="$HTTPS_KAPI" "http://127.0.0.1:$KAPI" || printf '\nUYARI: Tailscale yönlendirmesi kurulamadı.\n'
  fi
else
  printf '\nUYARI: Tailscale yok ya da bağlı değil; sistem yalnız bu makineden açılır: http://127.0.0.1:%s\n' "$KAPI"
fi

say "Hazır: $(get PUBLIC_URL)"
echo "Klasör: $DIR   Docker projesi: $PROJE   Uygulama kapısı: $KAPI   Tailscale kapısı: $HTTPS_KAPI"
[ "$(get DEMO_DATA)" = "true" ] && echo "Örnek hesaplar: sirket, digersirket, dogrulayici, idare, sistem  (parola: Deneme!123)"
if [ "${ACIK:-0}" = 1 ]; then echo "Herkese açık: Tailscale'i olmayan cihazlar (telefon vb.) da bu adresi açabilir."; else echo "Yalnız Tailscale'e bağlı cihazlar açabilir. Herkese açmak için: sudo HERKESE_ACIK=1 sh $0 $AD"; fi
echo "Güncellemek için aynı komutu yeniden çalıştırın. Bu klasörde kur.sh çalıştırmayın."
echo "İki kopyayı aynı anda açacaksanız birini ayrı tarayıcıda ya da gizli pencerede açın (aynı makine adı, aynı oturum çerezi)."
