#!/bin/bash
# Restoran servisinin veritabanı ve kullanıcısı (ADR-0003).
# Sadece Postgres volume'u boşken, ilk açılışta bir kez çalışır.
set -euo pipefail

psql -v ON_ERROR_STOP=1 --username postgres -v pw="$RESTAURANT_DB_PASSWORD" <<'EOSQL'
CREATE ROLE restaurant_svc LOGIN PASSWORD :'pw';
CREATE DATABASE restaurant OWNER restaurant_svc;
-- Varsayılan olarak her kullanıcı her DB'ye bağlanabilir; bunu kapatıyoruz.
REVOKE CONNECT ON DATABASE restaurant FROM PUBLIC;
EOSQL

# Uzantılar superuser ile, sadece ihtiyaç duyan DB'de açılır.
psql -v ON_ERROR_STOP=1 --username postgres --dbname restaurant <<'EOSQL'
CREATE EXTENSION IF NOT EXISTS postgis;
EOSQL
