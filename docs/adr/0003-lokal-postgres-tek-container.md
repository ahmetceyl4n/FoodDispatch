# 0003. Lokal geliştirmede tek Postgres container'ı, servis başına veritabanı ve kullanıcı

Durum: Kabul edildi · Tarih: 2026-12-05

## Bağlam
Her servisin kendi veritabanı olmalı ve servisler birbirinin veritabanına erişmemeli. Lokalde 6 servis çalışacak. Restoran PostGIS'e, Konum servisi TimescaleDB'ye ihtiyaç duyuyor.

## Seçenekler
- **A. Tek Postgres container'ı, servis başına ayrı database ve kullanıcı:** daha az RAM ve daha hızlı başlangıç. İzolasyonu yetkiler sağlar.
- **B. Servis başına ayrı Postgres container'ı:** gerçek izolasyon sağlar, ama lokal kaynak tüketimi ve başlatma süresi artar.

## Karar
A seçildi (Claude'un önerisi kabul edildi). İmaj PostGIS ve TimescaleDB'yi birlikte içeren `timescale/timescaledb-ha`.

## Sonuçlar
- Her servisin kendi kullanıcısı var ve sadece kendi veritabanına `CONNECT` yetkisi bulunuyor. `PUBLIC` rolünün bağlanma yetkisi hem servis veritabanlarından hem de `postgres` ve `template1` veritabanlarından kaldırılıyor. Bir servis yanlış connection string kullanırsa bağlantı reddedilir.
- Container çökerse tüm servislerin veritabanı gider; lokalde bu kabul edilebilir.
- Uzantılar (PostGIS, TimescaleDB) sadece onlara ihtiyaç duyan servisin veritabanında açılır.

## Ne zaman değiştiririz
Bu karar sadece lokal geliştirme için. Kubernetes (adım 6) ve bulut (adım 8) aşamasında veritabanı yerleşimi ayrıca karara bağlanır. Lokalde servisler farklı Postgres sürümlerine ihtiyaç duyarsa da B'ye geçilir.
