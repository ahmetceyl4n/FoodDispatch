#!/bin/bash
# Varsayılan veritabanlarına servis kullanıcılarının bağlanmasını engeller (ADR-0003).
# Postgres, PUBLIC rolüne her veritabanında CONNECT yetkisi verir; sadece superuser bağlanabilsin.
set -euo pipefail

psql -v ON_ERROR_STOP=1 --username postgres <<'EOSQL'
REVOKE CONNECT ON DATABASE postgres FROM PUBLIC;
REVOKE CONNECT ON DATABASE template1 FROM PUBLIC;
EOSQL
