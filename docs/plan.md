# FoodDispatch Proje Planı

Son güncelleme: 5 Aralık 2026 · Bu dosyanın düzenlenen asıl kopyası Claude Docs'taki "Kurye Platformu Proje Planı" dokümanıdır; orada bir şey değişirse bu dosyayı da güncelle.

## Amaç

Getir/Yemeksepeti benzeri bir yemek siparişi ve kurye takip platformu. Yol haritasındaki aşamalar ve mini deneyler bittikten sonra başlanacak final projesi.

TicketReserve'de olmayan konuları gerçekçi bir ortamda bir araya getirir: binlerce kuryeden sürekli gelen konum akışı, coğrafi sorgular, şehre göre veri bölümleme, gerçek servis ayrımı ve birden çok servisi kesen bir sipariş sagası. Mini deneylerde tek tek gördüğün desenlerin birbirini nasıl etkilediğini burada görürsün.

Tahmini süre: haftada 6–8 saatle 12–15 hafta.

## Kapsam

Her şeyi yazmaya çalışmak projeyi CRUD işine boğar. Sistem tasarımı açısından öğretici olan kısımlar gerçekten kurulur, geri kalanı bilerek basit tutulur.

| Gerçekten kurulacak | Basit tutulacak veya sahte |
| --- | --- |
| Kurye konum akışı (Kafka, 10 bin sanal kurye) | Menü yönetimi: seed verisiyle sabit menüler |
| Kurye eşleştirme (coğrafi arama, atomik atama) | Kimlik doğrulama: TicketReserve'deki JWT yapısını taşı |
| Sipariş sagası ve telafi adımları | Ödeme: bilerek yavaş ve hatalı çalışan sahte sağlayıcı |
| Müşteriye canlı kurye takibi (çok sunuculu WebSocket) | Arayüz: harita üzerinde kurye gösteren tek sayfa yeterli |
| Ödeme çağrılarında dayanıklılık (timeout, circuit breaker) | Bildirimler: e-posta/SMS yerine log |
| Restoran listesi: cache, teslimat bölgesi sorgusu, arama | Restoran ve kurye uygulamaları: simülatörler |
| Yük testi, trace'ler, kaos testi |  |

## Nasıl çalışılacak

Projeye yol haritası ve mini deneyler bittikten sonra başlanır; konuların temelini orada öğrenmiş olursun. Projede yeni olan birkaç konu (DDD, Helm, Terraform) ise her adımın başında kısa bir öğren-uygula döngüsüyle çalışılır.

**Her adımda izlenecek döngü**

1. **Öğren:** Adımın yeni kavramlarını kısaca çalış (ör. 2. adımdan önce aggregate ve saga)
2. **Karar ver:** Adımın tasarım sorularını seçenekleri ve trade-off'larıyla birlikte konuş, kararı ADR olarak yaz
3. **Uygula:** Önce kuralları ifade eden testler, sonra kod
4. **Doğrula:** "Bitti sayılır" kriterini ölçerek kontrol et
5. **Anlat:** Adımı birine anlatır gibi kısa bir özet yaz. Anlatamadığın yer, anlamadığın yerdir

**ADR nedir?**

ADR (Architecture Decision Record), önemli bir tasarım kararını neden verdiğini kaydeden kısa bir dokümandır. Her karar `docs/adr/` altında numaralı bir dosya olur (`0001-arama-icin-elasticsearch.md`). Kodu okuyan kişi ne yapıldığını görür; ADR ise neden yapıldığını ve neyin göze alındığını anlatır. Mülakatta "neden böyle yaptın?" sorusunun cevabı hazır olur.

```markdown
# 0001. Restoran araması için Elasticsearch

Durum: Kabul edildi · Tarih: 2027-03-10

## Bağlam
Hangi problemi çözüyoruz, hangi kısıtlar var (ölçek, ekip, süre)?

## Seçenekler
- Postgres full-text: artıları / eksileri
- Elasticsearch: artıları / eksileri

## Karar
Ne seçildi ve neden.

## Sonuçlar
Kazandıklarımız, bedeli, yeni riskler.

## Ne zaman değiştiririz
Bu kararı hangi koşulda yeniden düşünürüz?
```

**Claude Code ile çalışırken**

- Repodaki `CLAUDE.md`, Claude Code'a her önemli işten önce seçenekleri ve trade-off'ları açıklamasını, kararı sana bırakmasını ve sonra ADR taslağı yazmasını söyler
- Projenin kalbini (aggregate'ler, saga, kurye ataması, kilitler) kendin yaz; Claude Code açıklasın, sorgulasın ve review etsin. Mülakatta savunacağın kod bu
- Tekrar eden işleri (Helm chart, Terraform, CI dosyaları, Docker Compose) Claude Code yazabilir, ama her satırın ne yaptığını açıklatmadan birleştirme
- Adım sonunda Claude Code'dan sana o adımla ilgili mülakat soruları sormasını iste

## Mimari

Kod yazmadan önce hedef bu. Tasarım kararlarını verirken değişmesi normal; değişen her kutu için bir ADR yaz.

```mermaid
flowchart TB
    C[Müşteri uygulaması] --> GW
    R[Restoran simülatörü] --> GW
    K[Kurye simülatörü] --> GW
    GW["API Gateway: YARP<br/>yük dengeleme, JWT, rate limit, WebSocket"]

    subgraph Servisler
        ORD["Sipariş<br/>Order aggregate, saga, outbox"]
        PAY["Ödeme<br/>Payment aggregate, Polly"]
        RES["Restoran<br/>menü, teslimat bölgesi, arama"]
        MAT["Kurye eşleştirme<br/>atomik atama, TTL teklif"]
        LOC["Konum<br/>Kafka tüketicisi"]
        TRK["Canlı takip<br/>WebSocket + pub/sub"]
    end

    GW --> ORD & PAY & RES & MAT & LOC & TRK

    subgraph Altyapı
        PG[("PostgreSQL + PostGIS<br/>+ TimescaleDB")]
        RD[("Redis<br/>cache, GEO, kilit, pub/sub")]
        KF{{"Kafka<br/>konum ve sipariş olayları"}}
        ES[("Elasticsearch<br/>arama")]
        CH[("ClickHouse<br/>analitik")]
    end

    Servisler --> PG & RD & KF & ES
    KF --> CH
    OBS["Gözlemlenebilirlik: Prometheus, Grafana, OpenTelemetry"] -.-> Servisler
```

## Mikroservisler ve DDD

Her servis bir bounded context'e karşılık gelir; servis sınırları teknik katmanlara göre değil, iş alanının dilinin değiştiği yerlere göre çizilir. Servisler birbirinin veritabanına dokunmaz, sadece API ve olaylarla konuşur.

DDD her serviste aynı derinlikte uygulanmaz. İş kuralı yoğun context'lerde zengin domain model kullanılır, basit context'ler sade kalır. Bu ayrımı yapabilmek de DDD'nin bir parçası.

| Bounded context | Sorumluluk | Aggregate'ler | Yayınladığı olaylar | DDD derinliği |
| --- | --- | --- | --- | --- |
| Sipariş | Siparişin yaşam döngüsü, saga orkestrasyonu | `Order` (durum makinesi), `OrderItem` | `OrderPlaced`, `OrderConfirmed`, `OrderCancelled`, `OrderDelivered` | Zengin: aggregate, value object, domain event |
| Ödeme | Ödeme alma, iade, sağlayıcı entegrasyonu | `Payment` | `PaymentSucceeded`, `PaymentFailed`, `PaymentRefunded` | Zengin: para ve durum kuralları |
| Kurye eşleştirme | Uygun kuryeyi bulma, teklif, atama | `Courier`, `DeliveryOffer` | `CourierAssigned`, `OfferExpired` | Zengin: atama ve teklif kuralları |
| Restoran | Restoran, menü, teslimat bölgesi, sipariş onayı | `Restaurant` | `RestaurantAcceptedOrder`, `RestaurantRejectedOrder`, `MenuUpdated` | Orta: onay kuralları zengin, menü CRUD sade |
| Konum | Konum akışını alma ve saklama | Yok (veri akışı) | `CourierLocationUpdated` | Sade: DDD yerine akış işleme |
| Canlı takip ve bildirim | Müşteriye canlı konum, bildirimler | Yok | Yok (sadece tüketir) | Sade |

**Uygulanacak DDD kavramları**

- **Ubiquitous language:** Kodda ve dokümanda aynı kelimeler. "Sipariş onaylandı" restoranın kabul etmesi demek; bunu kodda `Confirm()` olarak tek bir yerde tanımla
- **Aggregate:** Kurallar aggregate'in içinde. `Order`'ın durumunu sadece kendi metotları değiştirebilir (`Pay()`, `Confirm()`, `AssignCourier()`); geçersiz geçiş hata döner
- **Value object:** `Money`, `Address`, `GeoLocation`, `OrderId`: kimliği olmayan, değeriyle karşılaştırılan, değiştirilemez tipler
- **Domain event:** Aggregate bir şey olduğunda olay üretir; olay outbox'a yazılır ve Kafka'ya integration event olarak yayınlanır. Domain event ile integration event'in farkını ADR'de açıkla
- **Context map:** Context'ler arası ilişki. Örneğin Ödeme, dış sağlayıcının modelini kendi modeline çeviren bir anti-corruption layer kullanır

**TicketReserve ile fark:** Orada iş kuralları handler'lardaydı ve entity'ler sadece veri taşıyordu (anemic model). Burada kurallar aggregate'lerde, vertical slice yapısı ise korunuyor.

## Kod ve repo yapısı

Tüm servisler tek bir repoda (monorepo) durur. Tek kişilik bir projede servis başına ayrı repo yönetmek sadece yük getirir; monorepo'da ise her servis kendi klasöründe bağımsız build, test ve deploy edilebilir. Servis içinde TicketReserve'deki vertical slice yapısı korunur, iş kuralları ayrı bir `Domain` projesinde durur.

```
FoodDispatch/
├─ src/
│  ├─ Services/
│  │  ├─ Ordering/
│  │  │  ├─ Ordering.Domain/          # Aggregate'ler, value object'ler, domain event'ler
│  │  │  │                            # (EF Core, ASP.NET gibi hiçbir altyapı bağımlılığı yok)
│  │  │  ├─ Ordering.Api/
│  │  │  │  ├─ Features/              # Vertical slice'lar: PlaceOrder, ConfirmOrder, ...
│  │  │  │  ├─ Infrastructure/        # DbContext, outbox, Kafka, Redis
│  │  │  │  └─ Program.cs
│  │  │  └─ Ordering.Contracts/       # Diğer servislerin dinlediği integration event'ler
│  │  ├─ Payment/  Restaurant/  CourierMatching/  Location/  Tracking/
│  ├─ Gateway/                        # YARP
│  └─ BuildingBlocks/                 # Ortak kod: Result, outbox, Kafka yardımcıları
├─ tests/                             # Servis başına unit, integration, mimari testler
├─ deploy/
│  ├─ docker-compose.yml              # Lokal geliştirme
│  ├─ helm/                           # Kubernetes chart'ları
│  └─ terraform/                      # Azure altyapısı
├─ docs/adr/                          # Mimari karar kayıtları
└─ .github/workflows/                 # CI/CD
```

- **`Domain` projesi bağımsız:** Hiçbir altyapı paketine referans vermez. Bu kural mimari testlerle korunur (aşağıda)
- **`Contracts` paylaşılır, `Domain` paylaşılmaz:** Servisler birbirinin sadece olay sözleşmelerini görür, iç modelini görmez
- **`BuildingBlocks` küçük kalmalı:** Paylaşılan kod servisleri birbirine bağlar; buraya sadece gerçekten ortak olan altyapı kodu girer, iş kuralı asla

## Test stratejisi

DDD testi kolaylaştırır: iş kuralları aggregate'lerde olduğu için onları veritabanı veya mesaj kuyruğu olmadan, milisaniyeler içinde test edebilirsin. Testlerin çoğu bu hızlı unit testler olur; az sayıda, daha yavaş ama gerçekçi testler de bunların üstüne gelir.

| Test türü | Neyi test eder | Araç | Örnek |
| --- | --- | --- | --- |
| Unit | Aggregate ve value object kuralları | xUnit, FluentAssertions | Ödenmemiş sipariş onaylanamaz; `Money` negatif olamaz |
| Integration | Bir servisin gerçek altyapıyla uçtan uca çalışması | Testcontainers (Postgres, Redis, Kafka), WebApplicationFactory | Sipariş verilince outbox'a olay yazılıyor ve Kafka'ya ulaşıyor |
| Eşzamanlılık | Yarış durumlarında doğruluk | Testcontainers + paralel istekler | 100 eşzamanlı siparişte hiçbir kurye iki kez atanmıyor |
| Contract | Servisler arası olay sözleşmelerinin bozulmaması | Pact veya şema snapshot testleri | `OrderConfirmed` olayından bir alan silinince test kırılıyor |
| Mimari | Kod yapısı kurallarının korunması | NetArchTest | `Domain` projesi EF Core'a referans vermiyor |
| Yük | Performans hedefleri | k6 | Akşam ve flaş kampanya senaryoları |

- Testler her PR'da CI'da çalışır; yük testleri ise elle veya zamanlanmış olarak
- Hedef yüzde 100 kapsam değil: aggregate kurallarının tamamı test edilsin, basit CRUD slice'larında integration test yeterli
- TDD'yi aggregate'lerde dene: önce kuralın testini yaz, sonra kodu. İlanlarda TDD sık geçiyor ve en kolay uygulandığı yer burası

## CI/CD ve Git akışı

Tek başına çalışsan da bir ekipteymiş gibi çalış: `main`'e doğrudan push yok, her değişiklik bir PR ile gelir ve CI yeşil olmadan birleşmez. GitHub geçmişin de böylece profesyonel bir çalışma düzenini gösterir.

**Git akışı**

- Kısa ömürlü branch'ler: `feature/order-saga`, `fix/courier-double-assign`
- Conventional Commits: `feat(ordering): add cancel compensation`, `fix(matching): ...`
- Her PR'da kısa bir açıklama: ne değişti, neden, nasıl test edildi. PR'ı kendin gözden geçir, gerekirse benden review iste
- Branch protection: CI geçmeden `main`'e birleştirme kapalı

**CI (her PR'da)**

1. Build ve kod analizi (`dotnet format`, analyzer uyarıları hata sayılır)
2. Unit, mimari ve contract testleri
3. Testcontainers ile integration testleri
4. Sadece değişen servisler için çalıştırma (monorepo'da path filtreleri)

**CD (`main`'e birleşince)**

1. Değişen servislerin Docker image'larını build et, commit SHA ile etiketle
2. Image'ları GitHub Container Registry'ye (veya Azure Container Registry'ye) gönder
3. Bulut ortamı açıkken: Helm ile AKS'ye deploy. Kapalıyken bu adım atlanır

**README'de görünecekler:** CI durum rozeti, test kapsamı ve bir deploy'un nasıl yapıldığının kısa anlatımı.

## Deployment: Kubernetes ve bulut

Sistem üç ortamda çalışır. Günlük geliştirme Docker Compose ile, Kubernetes pratiği lokal bir kümede yapılır; bulut ise sadece demo, yük testi ve kanıt toplamak için kısa süreliğine açılır. Kafka ve Elasticsearch içeren bir sistemi bulutta sürekli açık tutmak bir öğrenci bütçesi için pahalı.

| Ortam | Araç | Ne zaman | Maliyet |
| --- | --- | --- | --- |
| Lokal geliştirme | Docker Compose | Her gün | Yok |
| Lokal Kubernetes | kind + Helm | Deployment ve Kubernetes pratiği | Yok |
| Bulut | Azure AKS (Free tier) + Terraform | Birkaç günlük demo ve yük testi pencereleri | Yeni hesabın 200 dolarlık, 30 günlük kredisi |

**Kubernetes'te öğrenilecekler**

- Deployment, Service, ConfigMap, Secret, Ingress
- Readiness ve liveness probe'ları (servislerdeki health check uç noktalarına bağlı)
- Horizontal Pod Autoscaler: Sipariş servisi CPU'ya göre, konum tüketicisi Kafka gecikmesine göre (KEDA ile) ölçeklensin
- Kaynak istek ve limitleri (requests/limits)
- Her servis için bir Helm chart; ortam farkları `values` dosyalarında

**Bulut**

- **Neden Azure:** AKS'nin Free tier'ında kontrol düzlemi ücretsiz, sadece makinelere ödenir. AWS EKS'de kontrol düzlemi tek başına ayda yaklaşık 73 dolar. Azure'un .NET ekosistemiyle uyumu da ayrıca artı
- **Infrastructure as Code:** AKS kümesi, container registry ve ağ Terraform ile tanımlanır. `terraform apply` ile kur, demo ve testleri yap, `terraform destroy` ile sil. Altyapıyı kodla yönetmek ilanlarda ayrıca aranan bir beceri
- **Yönetilen servis mi, küme içi mi:** Postgres, Redis, Kafka ve Elasticsearch'ü küme içinde Helm ile çalıştırmak ucuz; Azure'un yönetilen servisleri (Azure Database for PostgreSQL, Event Hubs) daha gerçekçi ama pahalı. Bu bir ADR konusu
- **Kanıt topla:** Bulut açıkken k6 testlerini çalıştır, Grafana ekran görüntülerini ve test raporlarını README'ye koy. Sistem kapandıktan sonra da çalıştığı belgelenmiş olur

**Tahmini maliyet**

Tüm sistem (6 servis, Kafka, Elasticsearch, Postgres, Redis, Prometheus ve Grafana) yaklaşık 32 GB RAM ister; bu da 4 vCPU ve 16 GB RAM'li iki makine (D4s\_v5) demek. Fiyatlar yaklaşıktır, East US bölgesi için; disk, IP ve load balancer gibi küçük kalemler günde 1–2 dolar ekler.

| Senaryo | Hesap | Tutar |
| --- | --- | --- |
| Normal makinelerle 1 gün | 2 × 0,192 $ × 24 saat | \~9 $ |
| 5 günlük demo penceresi | \~9 $ × 5 + ek kalemler | \~50–55 $ |
| Spot makinelerle 5 gün | 2 × \~0,04 $ × 24 × 5 + ek kalemler | \~15–20 $ |
| Sürekli açık, 1 ay | 2 × \~140 $ + ek kalemler | \~300 $ |

Demo pencereleri 200 dolarlık kredinin içinde kalır; cebinden para çıkmaz. Kredi hesap açıldıktan sonraki 30 gün içinde kullanılmalı, bu yüzden Azure hesabını 9. adıma gelince aç. Sistemi sürekli açık tutmak ise kişisel bir proje için mantıklı değil.

**Maliyet kontrolü (atlanmamalı)**

- Azure'da bütçe ve harcama uyarısı kur (örneğin 20 ve 50 dolarda e-posta)
- Küçük düğüm boyutları, tek düğüm havuzu, mümkünse spot instance
- Her oturumun sonunda `terraform destroy`; unutulan bir küme krediyi günler içinde bitirir
- Kredi bittikten sonra hesap durur; devam etmek istersen kullandıkça öde planına geçmek senin kararın

## Kaba kapasite hesabı

Varsayımlar: günde 1 milyon sipariş, ortalama 10 bin aktif kurye, her kurye 4 saniyede bir \~100 baytlık konum gönderir. Akşam yemeği saatinde kurye sayısı \~2 katına, sipariş hızı \~5 katına çıkar.

| Kalem | Hesap | Sonuç |
| --- | --- | --- |
| Konum mesajı, ortalama | 10.000 kurye ÷ 4 sn | 2.500 mesaj/sn |
| Konum mesajı, akşam tepe | 20.000 kurye ÷ 4 sn | 5.000 mesaj/sn |
| Sipariş, ortalama | 1.000.000 ÷ 86.400 sn | \~12 sipariş/sn |
| Sipariş, akşam tepe | \~12 × 5 | \~60 sipariş/sn |
| Konum verisi, günlük | 2.500 × 86.400 × 100 bayt | \~21,6 GB/gün |
| Konum verisi, yıllık (ham) | 21,6 GB × 365 | \~7,9 TB/yıl |

**Çıkarımlar**

- Yazma yükünün neredeyse tamamı konumdan geliyor; sipariş trafiği konum trafiğinin yüzde birinin altında. Sistemin ölçek sorunu siparişte değil, konumda.
- Sipariş tarafı tek bir PostgreSQL'e rahatça sığar. Şehre göre sharding'in gerekçesi yük değil, şehirler arası izolasyon ve büyüme olur; bunu tasarımda dürüstçe yaz.
- Ham konum geçmişini süresiz tutmak pahalı: sıkıştırma, eski veriyi seyreltme (ör. 30 günden eskisi dakikada bir nokta) ve saklama süresi politikası gerekir.
- Son konum ve konum geçmişi farklı erişim desenlerine sahip: biri sürekli üzerine yazılan küçük bir veri (Redis), diğeri sadece eklenen büyük bir zaman serisi (TimescaleDB).

## Kod öncesi tasarım kararları

Koda başlamadan önce bu soruların her birine kısa, gerekçeli bir cevap yaz. Her cevap bir ADR olur; kodlarken fikrin değişirse ADR'yi güncelle ve nedenini not et.

**Veri**

- Veri hangi anahtara göre bölünür: şehir, kullanıcı, restoran? Bir siparişin tüm sorguları tek shard'da kalıyor mu?
- Hangi okumalar replikadan gelebilir, hangileri mutlaka primary'den gelmeli?
- "Bu adrese hangi restoranlar teslim ediyor" sorgusu için veri modeli ve indeks ne?
- Restoran araması: Elasticsearch ile Postgres full-text arasındaki trade-off ne? Veri Elasticsearch'e nasıl senkron tutulur (outbox, CDC), gecikmesi kabul edilebilir mi?

**Konum ve eşleştirme**

- Konum akışında partition anahtarı ne? Son konum ve geçmiş nerede tutulur, ne kadar süre saklanır?
- Tüketici geride kalırsa eski konumlar atlanabilir mi?
- Aynı kuryenin iki siparişe atanması nasıl önlenir: kilit mi, atomik işlem mi?
- Kurye konumu için hangi tutarlılık seviyesi yeterli, ödeme için hangisi gerekli?

**Servisler ve iletişim**

- Hangi servisler var, sınırlar nereden geçiyor?
- Hangi çağrı senkron (gRPC), hangisi asenkron (Kafka)?
- Sipariş sagasının adımları ve her adımın telafisi ne: restoran reddederse, kurye bulunamazsa, ödeme zaman aşımına uğrarsa?
- Hangi olaylar en az bir kez teslim edilmeli, hangilerinin kaybolması tolere edilebilir?

**Dayanıklılık ve operasyon**

- Ödeme sağlayıcısı çökerse sipariş akışı ne yapar?
- Akşam yoğunluğunda neyi yavaşlatır, neyi kapatırsın?
- "Sipariş verme" için SLO ne? Hangi metrikler alarm üretir?
- Bir siparişi uçtan uca izlemek için hangi kimlikler servisler arasında taşınır?

**Araç seçimleri**

Araçlar belli: gateway için YARP, dayanıklılık için Polly. Her biri için alternatifleri karşılaştırıp neden bunu seçtiğini ve ne zaman değiştireceğini yaz.

- **Gateway:** YARP mı, Nginx mi, ikisi birlikte mi? Canlıda gateway'in önüne ne koyardın, neden?
- **Dayanıklılık:** Polly ile Aşama 5'te kendi yazdığın circuit breaker arasındaki farklar neler? Hazır kütüphanenin sana kazandırdığı ve sakladığı ne?
- **Menü verisi:** Postgres JSONB mi, MongoDB mi? İkinci bir asıl veritabanının bedeli ne olurdu?
- **Konum geçmişi:** TimescaleDB mi, partition'lı normal bir Postgres tablosu mu? Mümkünse ikisini aynı veriyle ölç.
- **Teslimat bölgesi:** PostGIS poligonu mu, basit yarıçap mı? Hangisi gerçek ihtiyacı karşılıyor?
- **Analitik:** ClickHouse gerçekten gerekli mi, yoksa Postgres üzerinde bir rapor tablosu yeter mi?
- **Servisler arası çağrı:** gRPC mi, REST mi?

**DDD ve servis sınırları**

- Bounded context sınırları doğru mu? İki context aynı veriyi değiştiriyor mu?
- `Order` aggregate'inin sınırı ne: `OrderItem` içinde mi? Bir transaction'da tek aggregate değiştirme kuralı nerede zorlanıyor?
- Domain event ile integration event arasındaki fark ne? Domain event'ler aynı transaction içinde mi işlenir?
- Hangi context'te zengin model, hangisinde sade CRUD kullanıyorsun, neden?
- 6 servis doğru sayı mı? Konum ile Canlı takibi birleştirmek ya da modüler monolitle başlamak daha mı doğru olurdu?

**Deployment**

- Bulutta Postgres, Redis, Kafka ve Elasticsearch küme içinde mi, yönetilen servis olarak mı?
- Lokal Kubernetes için kind mı, minikube mi?
- Autoscaling hangi metriğe göre: CPU mu, Kafka gecikmesi mi?

## Yük ve arıza altında ayakta kalma

İki farklı durum var: trafiğin bir anda patlaması ve bir bileşenin çökmesi. İkisinde de hedef aynı: sistemin bir kısmı zorlansa da sipariş verme ve ödeme çalışmaya devam etmeli.

### Senaryo 1: Flaş kampanya

Saat 20:00'de 1 milyon kullanıcıya "ilk 10.000 siparişe %50 indirim" bildirimi gidiyor. Akşam yoğunluğu yarım saatte kademeli yükselir; bu ise saniyeler içinde gelir.

| Kalem | Varsayım | Sonuç |
| --- | --- | --- |
| Bildirimi ilk 2 dakikada açanlar | 1 milyonun %20'si | \~1.700 kullanıcı/sn |
| API isteği | Kullanıcı başına \~10 istek (restoran, menü, sepet) | \~17.000 istek/sn |
| Sipariş | Açanların %10'u, ilk 2 dakikada | \~170 sipariş/sn (akşam tepesinin \~3 katı) |
| Kupon yarışı | 10.000 kupon için binlerce eşzamanlı istek | İlk saniyelerde yoğun çekişme |

- **Önceden hazırlık:** Kampanya saati belli; cache'i önceden ısıt, kopya sayısını önceden artır. Autoscaling ani patlamaya genelde geç kalır.
- **Bildirimleri kademeli gönder:** 1 milyon bildirimi aynı saniyede atmak patlamayı kendin yaratmak demek; birkaç dakikaya yay ve jitter ekle.
- **Sanal bekleme odası:** Kullanıcıları sıraya al, sistemin kaldırabileceği hızda içeri al.
- **Asenkron sipariş alımı:** İsteği hemen kuyruğa yaz, kullanıcıya "siparişin alındı, onaylanıyor" de; kuyruk patlamayı tamponlar.
- **Kupon stoğu:** Redis'te atomik azaltma ile tek bir kupon bile fazla dağıtılmasın.
- **Restoran kapasitesi:** Bir restorana dakikada belirli sayıdan fazla sipariş gelirse "şu an yoğun" göster; sistem ayakta kalsa bile mutfak kalmaz.
- **Önceliklendirme:** Sipariş ve ödeme hep çalışsın; öneriler ve analitik gibi ikincil özellikler yoğunlukta kapatılsın.
- **Bulkhead ve bağlantı limitleri:** Bir servisin patlaması diğerlerinin bağlantı havuzunu tüketmesin.

### Senaryo 2: Bir bileşen çöktüğünde

| Katman | Yük artınca | Bir şey çökünce | Projedeki durum |
| --- | --- | --- | --- |
| Uygulama servisleri | Yatay kopyalar + load balancer | Health check ile ölü kopyanın trafikten çıkması, graceful shutdown | Ölçekleme var; health check ve graceful shutdown eklenecek |
| PostgreSQL | Read replica (okuma), şehre göre sharding (yazma), PgBouncer ile bağlantı havuzu | Replikanın otomatik olarak primary'ye yükseltilmesi (Patroni ile failover) | Replica ve sharding var; failover ve PgBouncer eklenecek |
| Redis | Redis Cluster ile veriyi bölme | Sentinel ile failover; Redis tamamen giderse veritabanına düşme (fallback) | Eklenecek |
| Kafka | Partition ve consumer sayısı | Replication factor 3, `min.insync.replicas` ile broker ölünce veri kaybetmemek | Replikasyon ayarları eklenecek |
| WebSocket | Çok sunucu + Redis pub/sub | Sunucu ölünce istemcinin otomatik yeniden bağlanması ve son durumu çekmesi | Çok sunucu var; yeniden bağlanma eklenecek |
| Ödeme sağlayıcı | — | Timeout, retry, circuit breaker; ödeme alınamazsa sipariş "beklemede" | Var |

## Kilometre taşları

Her adım bir öncekinin üzerine kurulur. "Dayandığı aşama" sütunu, o adımda yol haritasının hangi aşamasındaki bilgileri kullanacağını gösterir.

Tabloda üç kontrol noktası var. Her birinde durup projeyi toparlarsın: README ve ADR'ler güncel, ölçümler eklenmiş, GitHub'da sürüm etiketi atılmış. Böylece hangi noktada durursan dur, elinde bitmiş bir proje olur. v1.0'dan sonra projeyi CV'ye ekleyip başvurmaya başlayabilirsin; v2 ve v3 bu süreçte üstüne gelir.

| Adım | Süre | Ne kurulur | Dayandığı aşama | Bitti sayılır, eğer |
| --- | --- | --- | --- | --- |
| 0. Tasarım ve iskelet | 1–2 hafta | ADR'ler, context map, veri modeli; monorepo iskeleti, BuildingBlocks, Docker Compose, CI pipeline, branch protection | 0–7 | Tasarım soruları gerekçeli cevaplandı; boş servisler Compose ile ayağa kalkıyor; CI her PR'da build, test ve mimari testleri çalıştırıyor |
| 1. Restoranlar | 1 hafta | Restoran servisi, YARP gateway, JWT; restoran listesi, Redis cache, teslimat bölgesi sorgusu, Elasticsearch araması | 1, 2 | Restoranlar cache'ten hızlı dönüyor (k6 ile ölçüldü); unit ve integration testleri CI'da yeşil |
| 2. Sipariş ve ödeme | 2 hafta | `Order` ve `Payment` aggregate'leri, sahte ödeme sağlayıcı, Kafka (Compose'a eklenir), outbox'tan Kafka'ya yayın, saga ve telafi adımları (elle yazılır), Polly | 2, 4, 5 | Aggregate kurallarının tamamı unit testli; restoran reddedince veya ödeme düşünce sipariş tutarlı biçimde iptal ediliyor, provizyon kaldırılıyor (ADR-0018) |
| 3. Konum akışı | 1 hafta | Kurye simülatörü, yüksek hacimli Kafka topic'i (Kafka Aşama 2'de geldi), konum tüketicisi, Redis GEO, TimescaleDB | 4 | Saniyede 5.000 konum mesajı birikme olmadan işleniyor |
| 4. Kurye eşleştirme | 1 hafta | `Courier` ve `DeliveryOffer` aggregate'leri, yakındaki kuryeyi bulma, atomik atama, TTL'li teklif | 3 | 1000 eşzamanlı siparişte hiçbir kurye iki siparişe atanmıyor (eşzamanlılık testi CI'da) |
| 5. Canlı takip ve dayanıklılık | 1 hafta | Çok sunuculu WebSocket, rate limit, load shedding, contract testleri | 5 | Ödeme sağlayıcısı çökse de sipariş alınıyor; müşteri kuryeyi farklı sunucudan canlı izliyor |
| **Kontrol noktası: v1.0** | 2–3 gün | README, ADR'ler, mimari diyagram, kısa demo GIF'i; `v1.0` etiketi | — | Proje tek başına anlaşılır ve çalıştırılabilir durumda; CV'ye eklendi |
| 6. Kubernetes (lokal) | 1–2 hafta | Servis başına Helm chart, probe'lar, ConfigMap ve Secret'lar, HPA ve KEDA | 6 | Tüm sistem kind kümesinde tek komutla kalkıyor; bir pod silinince sistem kendiliğinden toparlanıyor; yük artınca pod sayısı artıyor |
| 7. Ölçüm ve kaos | 1 hafta | RED dashboard, uçtan uca trace, k6 akşam senaryosu, kaos testleri | 6 | Akşam senaryosunda sipariş verme SLO'su tutuyor; darboğaz trace'ten bulunup düzeltildi |
| 8. Bulut | 1 hafta | Terraform ile AKS ve registry, CD pipeline, bütçe uyarıları; bulutta k6 testleri | 6 | `main`'e birleşince otomatik deploy oluyor; akşam senaryosu bulutta koşuldu, kanıtlar README'de; `terraform destroy` sonrası hiçbir kaynak kalmıyor |
| **Kontrol noktası: v2.0** | 2–3 gün | Deployment rehberi, bulut test sonuçları ve Grafana ekran görüntüleri README'de; `v2.0` etiketi | — | Projenin Kubernetes'te ve bulutta çalıştığı belgelenmiş durumda |
| 9. Flaş kampanya ve arıza tatbikatı | 1–2 hafta | Kademeli bildirim, bekleme odası, asenkron sipariş alımı, kupon stoğu; Patroni, PgBouncer, Redis Sentinel, Kafka replikasyonu, WebSocket yeniden bağlanma; ClickHouse panosu | 1–6 | Spike testinde sipariş ve ödeme ayakta kalıyor; hiçbir kupon fazla dağıtılmıyor; primary veritabanı kapatılınca sistem kendiliğinden toparlanıyor |
| **Kontrol noktası: v3.0** | 2–3 gün | Spike ve arıza testlerinin sonuçları, kaos senaryoları README'de; `v3.0` etiketi | — | Proje tamamlandı |

## GitHub'da sunum

Yeni mezun olarak bu proje portföyünün merkezinde duracak. TicketReserve'deki README yaklaşımın (her kararın nedeni ve neyin bozulacağı) zaten çok iyi; burada da aynısını yap ve ölçümle destekle.

- **README:** Problem, kapsam, mimari diyagram, context map, kapasite hesabı, CI rozeti ve tek komutla çalıştırma (`docker compose up`)
- **`docs/adr/`:** Her tasarım kararı için kısa bir ADR: bağlam, karar, alternatifler, sonuçları
- **Ölçüm sonuçları:** Bulutta koşulan k6 raporları ve Grafana ekran görüntüleri; "öncesi/sonrası" karşılaştırmaları en dikkat çeken kısım
- **Deployment rehberi:** Lokal Kubernetes'e ve Azure'a nasıl kurulduğu, Terraform ve Helm adımları
- **Kaos senaryoları:** Neyi kapattın, sistem nasıl davrandı, neyi düzelttin
- **Bilinen sınırlar:** Neyi bilerek basit tuttun ve gerçek bir sistemde nasıl yapardın
