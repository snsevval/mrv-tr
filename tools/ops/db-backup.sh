#!/usr/bin/env bash
# MRV-TR veritabanı yedeği: tutarlı anlık görüntü (pg_dump, özel biçim) + SHA-256 + tablo satır sayıları (geri yükleme provasında karşılaştırılır).
# Kullanım:  DATABASE_URL=postgres://kullanici:parola@sunucu:5432/mrvtr  BACKUP_DIR=/yedek  RETENTION_DAYS=30  ./db-backup.sh
set -euo pipefail
: "${DATABASE_URL:?DATABASE_URL tanımlı değil (postgres://kullanici:parola@sunucu:5432/mrvtr)}"
OUT_DIR="${BACKUP_DIR:-./backups}"
RETENTION_DAYS="${RETENTION_DAYS:-30}"
mkdir -p "$OUT_DIR"
STAMP="$(date -u +%Y%m%dT%H%M%SZ)"
FILE="$OUT_DIR/mrvtr-$STAMP.dump"

# Tek bir REPEATABLE READ işleminde alınır: yedek boyunca yazılanlar yedeği tutarsız yapmaz
pg_dump --format=custom --no-owner --no-privileges --dbname="$DATABASE_URL" --file="$FILE.part"
mv "$FILE.part" "$FILE"
sha256sum "$FILE" | awk '{print $1}' > "$FILE.sha256"

# Satır sayıları (yedekle aynı an değil ama prova için kaba doğrulama; büyük farklar alarm)
psql "$DATABASE_URL" -At -c "
  SELECT 'Organizations', count(*) FROM \"Organizations\" UNION ALL
  SELECT 'Ships', count(*) FROM \"Ships\" UNION ALL
  SELECT 'AspNetUsers', count(*) FROM \"AspNetUsers\" UNION ALL
  SELECT 'MonitoringPlans', count(*) FROM \"MonitoringPlans\" UNION ALL
  SELECT 'EmissionReports', count(*) FROM \"EmissionReports\" UNION ALL
  SELECT 'Voyages', count(*) FROM \"Voyages\" UNION ALL
  SELECT 'StoredDocuments', count(*) FROM \"StoredDocuments\" UNION ALL
  SELECT 'AuditEntries', count(*) FROM \"AuditEntries\";" > "$FILE.counts"

# Saklama süresi dolan yedekler silinir
find "$OUT_DIR" -name 'mrvtr-*.dump*' -mtime +"$RETENTION_DAYS" -delete
echo "Yedek: $FILE ($(du -h "$FILE" | cut -f1)), SHA-256: $(cat "$FILE.sha256")"
