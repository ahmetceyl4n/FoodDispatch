#!/bin/bash
# Identity servisinin veritabanı ve kullanıcısı (ADR-0003, ADR-0016).
# Sadece Postgres volume'u boşken, ilk açılışta bir kez çalışır.
# Volume zaten varsa elle çalıştır:
#   docker compose -f deploy/docker-compose.yml exec postgres bash /docker-entrypoint-initdb.d/02-identity.sh
set -euo pipefail

psql -v ON_ERROR_STOP=1 --username postgres -v pw="$IDENTITY_DB_PASSWORD" <<'EOSQL'
CREATE ROLE identity_svc LOGIN PASSWORD :'pw';
CREATE DATABASE identity OWNER identity_svc;
REVOKE CONNECT ON DATABASE identity FROM PUBLIC;
EOSQL
