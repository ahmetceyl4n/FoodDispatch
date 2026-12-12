# Yük testleri (k6)

k6 kurulumu gerekmez; Docker imajıyla çalışır ve compose ağındaki API'ye bağlanır.

## GET /restaurants/{id}: cache'li ve cache'siz

```bash
# 1. Cache'li (normal compose)
docker compose -f deploy/docker-compose.yml up -d --build
docker run --rm -i --network fooddispatch_default -e BASE_URL=http://restaurant-api:8080 \
  grafana/k6 run - < tests/load/get-restaurant.js

# 2. Cache'siz (Redis'e ulaşılamıyor, her istek Postgres'e gider)
docker compose -f deploy/docker-compose.yml -f tests/load/no-cache.override.yml up -d restaurant-api
docker run --rm -i --network fooddispatch_default -e BASE_URL=http://restaurant-api:8080 \
  grafana/k6 run - < tests/load/get-restaurant.js

# 3. Normale dön
docker compose -f deploy/docker-compose.yml up -d restaurant-api
```

Sonuçlar lokal makineye göre değişir; mutlak sayılardan çok iki koşunun oranı anlamlıdır.

## Sonuçlar (lokal, 2026-12-12)

50 sanal kullanıcı, 30 sn, 20 ürünlü tek restoran. Docker Desktop (Windows), aynı makinede Postgres + Redis + API.

| | Saniyede istek | Ortalama | Medyan | p95 | Hata |
|---|---|---|---|---|---|
| Cache'li | 23.315 | 2,0 ms | 1,7 ms | 4,2 ms | %0 |
| Cache'siz | 4.705 | 10,2 ms | 8,5 ms | 21,2 ms | %0 |
| Fark | ~5 kat | ~5 kat | ~5 kat | ~5 kat | |

Not: tek bir restoran sorgulandığı için cache'siz koşuda da Postgres aynı satırları bellekten okuyor; gerçek trafikte (çok sayıda farklı restoran, diskten okuma) fark daha büyük olabilir.
