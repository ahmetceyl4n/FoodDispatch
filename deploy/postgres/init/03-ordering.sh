#!/bin/bash
# Ordering servisinin veritabanı ve kullanıcısı (ADR-0003).
# Sadece Postgres volume'u boşken, ilk açılışta bir kez çalışır.
# Volume zaten varsa elle çalıştır:
#   docker compose -f deploy/docker-compose.yml exec postgres bash /docker-entrypoint-initdb.d/03-ordering.sh
set -euo pipefail

psql -v ON_ERROR_STOP=1 --username postgres -v pw="$ORDERING_DB_PASSWORD" <<'EOSQL'
CREATE ROLE ordering_svc LOGIN PASSWORD :'pw';
CREATE DATABASE ordering OWNER ordering_svc;
REVOKE CONNECT ON DATABASE ordering FROM PUBLIC;
EOSQL
