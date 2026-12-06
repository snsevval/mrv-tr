#!/bin/sh
# MRV-TR veritabanını bir yedekteki hâline döndürür. Şu anki veriler silinir; önce otomatik bir yedek daha alınır.
# Kullanım:  sudo sh /opt/mrv-tr/deploy/yedekten-don.sh /opt/mrv-tr/deploy/yedekler/mrvtr-2026-12-08-023000.dump
set -eu
[ $# -eq 1 ] && [ -s "$1" ] || { echo "Kullanım: sudo sh yedekten-don.sh <yedek dosyası>" >&2; exit 1; }
backup="$(cd "$(dirname "$1")" && pwd)/$(basename "$1")"
cd "$(dirname "$0")"

echo "DİKKAT: sistemdeki şu anki veriler silinecek ve şu yedekteki hâline dönülecek:"
echo "  $backup"
printf 'Devam etmek için EVET yazın: '
read -r answer
[ "$answer" = "EVET" ] || { echo "Vazgeçildi."; exit 1; }

sh ./yedek-al.sh   # dönüşten önceki hâl de saklansın
docker compose stop app
docker compose exec -T db psql -q -U mrvtr -d postgres -c "DROP DATABASE IF EXISTS mrvtr WITH (FORCE);" -c "CREATE DATABASE mrvtr OWNER mrvtr;"
docker compose exec -T db pg_restore -U mrvtr -d mrvtr --no-owner < "$backup"
docker compose start app
echo "Tamam: veriler yedekteki hâline döndü."
