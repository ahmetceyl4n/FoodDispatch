# API Gateway

Servislerin önündeki tek giriş noktası: YARP (adım 1).

## API gateway ve reverse proxy: YARP (adım 1, 2026-12-17)
- Ne: İstemcinin konuştuğu tek adres. Gelen isteği kurallara göre doğru servise iletir (reverse proxy); kimlik doğrulama, rate limit gibi ortak işleri servislerden önce tek yerde yapar. YARP'ta **route** hangi isteğin nereye gideceğini (yol, metot), **cluster** o isteği karşılayabilecek adresleri (destination), yük dengelemeyi ve health check'i tanımlar.
- Neden kullandık: İstemci altı servisin adresini bilmesin; JWT ve rate limit her serviste tekrar etmesin. YARP bir ASP.NET Core uygulaması olduğu için önüne bildiğimiz middleware'ler (authentication, rate limiting) aynı kodla konuyor.
- Alternatifler: Nginx/Envoy (çok hızlı ve olgun, ama ayarlar config dilinde; .NET middleware'leri kullanılamaz), bulut gateway'leri (Azure API Management: lokalde yok, pahalı), gateway'siz (istemci her servisi bilir, ortak işler her serviste tekrar eder).

---

## Mülakat soruları

**API gateway ve reverse proxy: YARP**

- "Gateway tek hata noktası olmaz mı?" Olur; bu yüzden gateway durumsuz (stateless) tutulur ve birden fazla kopya çalıştırılır, önüne bir load balancer konur. İçinde iş kuralı olmadığı için kopyalamak kolaydır.
- "Gateway ile reverse proxy farkı ne?" Reverse proxy isteği iletir; gateway iletmenin yanında kimlik doğrulama, rate limit, yönlendirme kuralları gibi ortak API işlerini de üstlenir. YARP bir reverse proxy kütüphanesi; middleware'lerle gateway'e dönüşüyor.
