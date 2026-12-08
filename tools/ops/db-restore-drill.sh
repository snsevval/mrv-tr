#!/usr/bin/env bash
# Geri yükleme provası: en son yedeği BOŞ bir prova veritabanına yükler, bütünlüğünü (SHA-256) ve satır sayılarını doğrular,
# geçen süreyi (gerçekleşen RTO'nun veritabanı kısmı) raporlar. Canlı veritabanına ASLA dokunmaz.
# Kullanım:  DRILL_DATABASE_URL=postgres://kullanici:parola@sunucu:5432/mrvtr_drill  BACKUP_DIR=/yedek  ./db-restore-drill.sh [yedek.dump]
set -euo pipefail
: "${DRILL_DATABASE_URL:?DRILL_DATABASE_URL tanımlı değil (boş bir prova veritabanı)}"
OUT_DIR="${BACKUP_DIR:-./backups}"
FILE="${1:-$(ls -1t "$OUT_DIR"/mrvtr-*.dump | head -1)}"
[ -f "$FILE" ] || { echo "Yedek bulunamadı: $FILE"; exit 1; }
case "$DRILL_DATABASE_URL" in *_drill*|*drill*) ;; *) echo "Güvenlik: prova veritabanının adında 'drill' geçmeli"; exit 1;; esac

echo "Yedek: $FILE"
[ "$(sha256sum "$FILE" | awk '{print $1}')" = "$(cat "$FILE.sha256")" ] || { echo "HATA: SHA-256 tutmuyor (yedek bozulmuş)"; exit 1; }
echo "Bütünlük: SHA-256 doğru"

START=$(date +%s)
pg_restore --clean --if-exists --no-owner --no-privileges --exit-on-error --dbname="$DRILL_DATABASE_URL" "$FILE"
END=$(date +%s)
echo "Geri yükleme süresi: $((END - START)) sn"

FAIL=0
while IFS='|' read -r table expected; do
  actual=$(psql "$DRILL_DATABASE_URL" -At -c "SELECT count(*) FROM \"$table\"")
  if [ "$actual" = "$expected" ]; then echo "  ✓ $table: $actual"; else echo "  ✗ $table: yedekte $expected, geri yüklenen $actual"; FAIL=1; fi
done < "$FILE.counts"
[ $FAIL -eq 0 ] && echo "PROVA BAŞARILI" || { echo "PROVA BAŞARISIZ"; exit 1; }
