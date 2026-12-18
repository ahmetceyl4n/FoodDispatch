# Yük testleri (k6)

k6 kurulumu gerekmez; Docker imajıyla çalışır ve compose ağındaki gateway'e bağlanır.
Script, yazma istekleri için seed edilen restoran sahibi hesabıyla (`owner@fooddispatch.local`) login olur;
şifre `deploy/.env` dosyasındaki `SEED_USER_PASSWORD`.

## GET /restaurants/{id}: cache'li ve cache'siz

```bash
# Git Bash, repo kökünden. Şifreyi .env'den okur.
export $(grep SEED_USER_PASSWORD deploy/.env)

# 1. Cache'li (normal compose)
docker compose -f deploy/docker-compose.yml up -d --build
docker run --rm -i --network fooddispatch_default -e BASE_URL=http://gateway:8080 -e SEED_USER_PASSWORD \
  grafana/k6 run - < tests/load/get-restaurant.js

# 2. Cache'siz (Redis'e ulaşılamıyor, her istek Postgres'e gider)
docker compose -f deploy/docker-compose.yml -f tests/load/no-cache.override.yml up -d restaurant-api
docker run --rm -i --network fooddispatch_default -e BASE_URL=http://gateway:8080 -e SEED_USER_PASSWORD \
  grafana/k6 run - < tests/load/get-restaurant.js

# 3. Normale dön
docker compose -f deploy/docker-compose.yml up -d restaurant-api
```

Sonuçlar lokal makineye göre değişir; mutlak sayılardan çok iki koşunun oranı anlamlıdır.

## Sonuçlar (lokal, 2026-12-18, gateway üzerinden)

50 sanal kullanıcı, 30 sn, 20 ürünlü tek restoran. İstekler gateway'den (YARP) geçer; gateway ve restoran servisi JWT middleware'ini çalıştırır (GET anonim). Docker Desktop (Windows), k6 dahil her şey aynı makinede.

| | Saniyede istek | Ortalama | Medyan | p95 | Hata |
|---|---|---|---|---|---|
| Cache'li | 11.749 | 4,1 ms | 3,6 ms | 7,7 ms | %0 |
| Cache'siz | 4.247 | 11,4 ms | 10,3 ms | 19,9 ms | %0 |
| Fark | ~2,8 kat | ~2,8 kat | ~2,9 kat | ~2,6 kat | |

Gateway öncesi ölçümle (aşağıda) karşılaştırma:
- Cache'siz yol neredeyse aynı (4.705 → 4.247 istek/sn): süreyi Postgres belirliyor, gateway'in eklediği ~1 ms küçük kalıyor.
- Cache'li yol yarıya indi (23.315 → 11.749 istek/sn, 2,0 → 4,1 ms): Redis cevabı o kadar hızlı ki artık en pahalı adım gateway'in fazladan ağ adımı. Aynı makinede k6, gateway ve API aynı CPU'yu paylaştığı için bu fark lokalde abartılı görünür.
- Bu yüzden oran 5 kattan 2,8 kata düştü; cache'in kazandırdığı mutlak süre (~7 ms) aynı kaldı.

## Sonuçlar (lokal, 2026-12-12, gateway öncesi: doğrudan restaurant-api)

50 sanal kullanıcı, 30 sn, 20 ürünlü tek restoran. Docker Desktop (Windows), aynı makinede Postgres + Redis + API.

| | Saniyede istek | Ortalama | Medyan | p95 | Hata |
|---|---|---|---|---|---|
| Cache'li | 23.315 | 2,0 ms | 1,7 ms | 4,2 ms | %0 |
| Cache'siz | 4.705 | 10,2 ms | 8,5 ms | 21,2 ms | %0 |
| Fark | ~5 kat | ~5 kat | ~5 kat | ~5 kat | |

Not: tek bir restoran sorgulandığı için cache'siz koşuda da Postgres aynı satırları bellekten okuyor; gerçek trafikte (çok sayıda farklı restoran, diskten okuma) fark daha büyük olabilir.
