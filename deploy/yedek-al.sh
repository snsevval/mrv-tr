#!/bin/sh
# MRV-TR veritabanı yedeği: deploy/yedekler/ klasörüne tarihli bir dosya yazar; 30 günden eski yedekleri siler.
# Elle:      sudo sh /opt/mrv-tr/deploy/yedek-al.sh
# Her gece:  sudo crontab -e  →  30 2 * * * sh /opt/mrv-tr/deploy/yedek-al.sh >> /opt/mrv-tr/deploy/yedekler/yedek.log 2>&1
set -eu
cd "$(dirname "$0")"
mkdir -p yedekler
chmod 700 yedekler
file="yedekler/mrvtr-$(date +%Y-%m-%d-%H%M%S).dump"
[ ! -e "$file" ] || file="yedekler/mrvtr-$(date +%Y-%m-%d-%H%M%S)-$$.dump"   # var olan yedeğin üzerine asla yazma
docker compose exec -T db pg_dump -U mrvtr -d mrvtr -Fc > "$file.tmp"
[ -s "$file.tmp" ] || { rm -f "$file.tmp"; echo "HATA: yedek boş çıktı." >&2; exit 1; }
mv "$file.tmp" "$file"
find yedekler -name 'mrvtr-*.dump' -mtime +30 -delete
echo "$(date '+%Y-%m-%d %H:%M') yedek alındı: $(pwd)/$file ($(du -h "$file" | cut -f1))"
