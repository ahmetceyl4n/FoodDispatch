# 0007. Slice içi akış için MediatR 12.x

Durum: Kabul edildi · Tarih: 2026-12-11

## Bağlam
Servisler vertical slice yapısında: her kullanım senaryosunda command/query, handler, endpoint ve validator bir arada. Validation, loglama ve tracing gibi her handler'da tekrar eden işleri tek bir yerde yazmak istiyoruz. MediatR 13.0 ile birlikte ticari lisansa geçti. 12.5.0, Apache-2.0 lisanslı son sürüm.

## Seçenekler
- **A. MediatR 12.5.0:** Endpoint `ISender.Send` çağırır; ortak işler pipeline behavior olarak yazılır. Behavior'lar `Send` çağrılan her yerde (HTTP, Kafka consumer, background job) çalışır. Güncellenmeyen bir sürüme kilitlenilir.
- **B. Mediator yok:** Endpoint, handler'ı doğrudan çağırır; ortak işler endpoint filter ile yazılır. Ek paket yok, kod doğrudan takip edilir; ama filter'lar sadece HTTP isteklerinde çalışır.
- **C. Mediator (martinothamar, MIT):** MediatR'a benzer API, source generator tabanlı; daha az bilinen bir kütüphane.

## Karar
A seçildi. MediatR daha mantıklı geldi. Behavior'lar sayesinde OpenTelemetry ve Grafana ile takip daha rahat olacak.

## Sonuçlar
- Tracing, loglama ve validation behavior'ları bir kez yazılır ve HTTP dışındaki çağrılarda da çalışır.
- Kod akışı dolaylı: endpoint'ten handler'a F12 ile doğrudan gidilmez.
- 12.x güncelleme almıyor. Lisans değişikliği ve sürüm kilidi bilinçli kabul edildi.

## Ne zaman değiştiririz
12.x'te bir güvenlik açığı çıkarsa veya .NET'in yeni bir sürümüyle uyumsuz hale gelirse B veya C'ye geçilir. Handler'lar MediatR arayüzlerine ince bir katmanla bağlı olduğu için geçiş servis servis yapılabilir.
