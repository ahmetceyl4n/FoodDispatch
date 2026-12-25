# Öğrenme notları

Projede öğrendiklerim konu konu. Her konu klasöründe:

- `notlar.md`: kavramlar, neden kullandığımız, alternatifler; en sonda o konunun **bütün mülakat soruları** toplu.
- `nasil-calisir.md` (büyük akışlarda): sistemin senaryolarla, kodun gerçek çalışma sırasıyla anlatımı.

Bildiğim ve bilmediğim konuların listesi `topics.md` (yerel, repoda yok).

## Mülakatta cevap kalıbı

Her cevabı üç adımla kur; üçüncüsü en çok atlanan, mülakatçının asıl aradığı kısım:

1. **Ne yaptım:** tek cümle.
2. **Neden:** alternatifi neydi, neden onu seçmedim.
3. **En kötü durumda ne olur:** ne bozulur, ne kadar sürer, neyle sınırlanıyor.

> Örnek (cache): "Değişiklikte cache'i siliyorum, çünkü güncellemekten daha basit ve hataya daha az açık. En kötü durumda silme başarısız olur ya da yarış durumu çıkar; müşteri eski fiyatı en fazla 10 dakika görür, TTL bunu sınırlıyor."

Sayı varsa sayıyı söyle (10 dakika, ~7 ms); tahmin değil, ölçüm.

| Konu | Ne var | Dosyalar |
| --- | --- | --- |
| [Elasticsearch](elasticsearch/) | Elasticsearch, Türkçe analyzer, mapping, reindex ve alias, sadece id taşıyan event | [notlar](elasticsearch/notlar.md) · [nasıl çalışır](elasticsearch/nasil-calisir.md) |
| [Outbox](outbox/) | Aynı transaction'da event, polling, SKIP LOCKED, hata türleri ve backoff, domain/integration event | [notlar](outbox/notlar.md) · akış: [elasticsearch/nasil-calisir](elasticsearch/nasil-calisir.md) |
| [Concurrency](concurrency/) | Aggregate versiyonu, xmin → sayaç, AsNoTracking tuzağı | [notlar](concurrency/notlar.md) |
| [Caching](caching/) | Redis cache, değişince silme + TTL | [notlar](caching/notlar.md) |
| [Geospatial](geospatial/) | PostGIS, teslimat bölgesi, NTS | [notlar](geospatial/notlar.md) |
| [API Gateway](api-gateway/) | YARP, route/cluster, gateway'in görevleri | [notlar](api-gateway/notlar.md) |
| [Authentication](authentication/) | JWT nerede doğrulanır, RSA ve JWKS, ASP.NET Identity, login güvenliği | [notlar](authentication/notlar.md) · [nasıl çalışır](authentication/nasil-calisir.md) |
| [Kafka](kafka/) | Parçalar (topic, partition, key, consumer group), key ile sıra ve onu bozan durumlar, competing consumers | [notlar](kafka/notlar.md) |
| [Saga](saga/) | Orchestration ve orkestratörün yeri, provizyonlu ödeme, tahsilat hatası, ayrı saga durumu, komut ve olay | [notlar](saga/notlar.md) |
| [General](general/) | Monorepo, CI, factory method, doğrulama, EF constructor | [notlar](general/notlar.md) |

## Not şablonu

```markdown
## Kavram adı (adım X, tarih)
- Ne: 1-2 cümlelik sade açıklama
- Neden kullandık: bu projedeki somut gerekçe
- Alternatifler: ve neden seçilmedikleri
```
Mülakat soruları notun içine değil, dosyanın sonundaki **Mülakat soruları** bölümüne, notun başlığı altına yazılır. Aynı kavram tekrar çıkarsa yeni not açılmaz, mevcut not güncellenir.
