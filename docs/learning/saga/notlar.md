# Saga (sipariş akışı)

Sipariş, ödeme ve restoran onayının birlikte yönetimi. Kararlar: ADR-0018. Mesajlaşma: [../kafka/notlar.md](../kafka/notlar.md).

## Orchestration ve orkestratörün yeri (adım 2, 2026-12-21)
- Ne: Saga, tek bir transaction'a sığmayan ve birden fazla servisi kesen bir süreci adım adım yürütür. Bir adım düşerse önceki adımlar telafi edilir.
  - **Orchestration:** Akışı tek bir yönetici yürütür.
  - **Choreography:** Yönetici yoktur; her servis olayları dinleyip kendi adımını atar.
- Neden orchestration: Akış çok adımlı ve sırası önemli (provizyon → restoran → tahsilat). Telafi de sıraya bağlı. Akış tek bir yerde yazılı olmalı; "sipariş hangi adımda?" sorusu tek bir yerden cevaplanmalı. Plan bunu baştan belirlemişti.
- Orkestratör nereye konur, üç soru:
  1. Süreç kimin? Siparişin yaşam döngüsü, yani Ordering'in.
  2. Süreci kim başlatıyor ve sonucu kimi ilgilendiriyor? İstek Ordering'e geliyor, sonuç (onay ya da iptal) Ordering'in verisi.
  3. Bağımlılık hangi yöne gidiyor? Payment ve Restaurant akıştan habersiz kalmalı, sadece yeteneklerini sunmalı. Payment "şu tutarı ayır" der, sonra restoranın devreye gireceğini bilmez.
- İsimlendirme: Ordering servisin tamamı, Order onun Domain projesindeki aggregate. Saga Ordering.Api'de durur; olay dinleyip komut göndermek altyapı işi, Domain'e girmez.
- Alternatifler:
  - Ayrı bir orkestratör servisi: Sürecin doğal bir sahibi yoksa mantıklı. Bizde ikinci bir Ordering olurdu, çünkü o servis de siparişin durumunu tutmak zorunda kalırdı.
  - Choreography: Akış hiçbir yerde yazılı olmaz, telafi dağınık kalır.
- Kütüphaneler: MassTransit (state machine), NServiceBus, Wolverine. Ayrıca Temporal, Dapr Workflow ve Durable Functions gibi workflow motorları var: saga düz kod gibi yazılır, motor her adımı kaydeder. Biz sagayı elle yazıyoruz; durumu saklama, tekrar gelen mesaj ve timeout gibi işleri kütüphane saklamasın diye. Gerçek bir projede büyük ihtimalle bunlardan biri kullanılır.

## Provizyonlu ödeme (adım 2, 2026-12-21)
- Ne: Provizyon (authorize), bankanın tutarı kartta bloke etmesi. Para çekilmez, müşteri harcayamaz, ama hâlâ hesabında durur. Sonra ya tahsil edilir (capture) ya da bloke kaldırılır (void). Otel depozitosu ve benzin pompası gibi.
- Akış:
  1. Provizyon istenir. Başarısız olursa sipariş iptal edilir; para çekilmediği için telafi gerekmez.
  2. Restoranın cevabı beklenir. Ret gelirse ya da cevap süresinde gelmezse provizyon kaldırılır, sipariş iptal edilir.
  3. Restoran kabul ederse sipariş onaylanır ve tahsilat istenir.
- Neden: Daha gerçekçi ve iki tarafı da mağdur etmez. Restoran parası güvence altına alınmamış bir sipariş için çalışmaz. Reddedilen siparişte müşterinin parası çekilmediği için iade beklemez.
- Alternatifler:
  - Önce çek, sonra restoran: Ret durumunda iade gerekir, müşteri günlerce bekleyebilir.
  - Önce restoran, sonra ödeme: Ödeme düşerse restoranın hazırlamaya başladığı yemek çöpe gider ve bunun telafisi yoktur.
- İki bekleme, iki farklı timeout:
  - Provizyonu makine (banka) verir, 1-2 saniye sürer; timeout 30 sn.
  - Restoranın cevabını bir insan verir, dakikalar sürebilir; timeout 5 dk, süre dolarsa ret sayılır.
- İade yine gerekir: Tahsilattan sonra iptal edilen siparişlerde (örneğin Aşama 4'te kurye bulunamazsa).

## Tahsilat başarısız olursa (adım 2, 2026-12-21)
- Ne: Sipariş onaylanır, tahsilat arkada tekrar denenir.
- Önce zamanı ayır:
  - Sağlayıcı sipariş anında çökerse provizyon başarısız olur ve sipariş hiç gerçekleşmez, kimse etkilenmez.
  - Tahsilat anında çökerse işlem zaten gerçekleşmiştir: para bloke edilmiş, restoran yemeği hazırlıyor. Tahsilat sadece bloke edilen parayı almak, bir tür evrak işi.
- Neden: Para zaten bloke. Tahsilatın başarısız olması sağlayıcının sorunu, restoranın ya da müşterinin değil. İptal edilirse yemek çöpe gider ve müşteri aç kalır.
- Hata türleri:
  - Geçici (sağlayıcı çökük, timeout): İki katmanda tekrar denenir. Önce Polly saniyeler içinde dener, olmazsa saga dakikalar boyunca artan aralıklarla.
  - Kalıcı (blokenin süresi dolmuş, kart kapanmış): Ödeme "tahsil edilemedi" olarak işaretlenir ve alarm üretilir.
- En kötü durum: Sağlayıcı blokenin süresi (genelde 7 gün) dolana kadar ayağa kalkmazsa para alınamaz ve platform kaybeder. Bunun otomatik bir telafisi yok, operasyon ekibine düşer. Her hatanın otomatik bir telafisi olmaz.
- Alternatifler: Tahsilat bitene kadar siparişi bekletmek (sağlayıcı çökünce bütün siparişler takılır) ya da hemen iptal etmek (platformun sorununun cezasını kullanıcılar öder).

## Saga'nın durumu ayrı bir OrderSaga'da (adım 2, 2026-12-21)
- Ne: Saga'nın adımı, timeout süreleri ve deneme sayısı Ordering'deki ayrı bir `OrderSaga` tablosunda durur. `Order` sadece iş kurallarını tutar. İkisi aynı veritabanında, aynı transaction'da güncellenir.
- Neden: Order bir aggregate root ve iş kurallarının ("ödenmemiş sipariş onaylanamaz") sorumlusu. "Restoran 5 dakikadır cevap vermedi" ise süreç takibi. Ayırınca Order küçük ve kolay test edilebilir kalır. Aşama 4'te kurye adımı eklenince Order değişmez.
- Alternatif: Durumu Order'ın içinde tutmak. Daha az kod, ama timeout gibi süreç detayları aggregate'e karışır.

## Saga içinde komut, sonucu olay (adım 2, 2026-12-21)
- Ne:
  - **Komut** "şunu yap" der ve tek bir alıcısı vardır: `AuthorizePayment`, `VoidPayment`, `RequestRestaurantAcceptance`.
  - **Olay** "şu oldu" der, isteyen dinler: `PaymentAuthorized`, `OrderConfirmed`.
  - Orkestratör komut gönderir, cevaplar olay olarak döner. Saga bitince sonucu (`OrderConfirmed`, `OrderCancelled`) olay olarak yayınlanır.
- Neden: Orchestration'ı seçtiğimiz için komut kullanmak zorundayız. Sadece olay kullansaydık Payment "sipariş verilince provizyon al" kuralını kendisi taşırdı; akışın kontrolü dağılır ve choreography'ye dönüşürdü. Sonucun olay olması ise yeni dinleyicilerin (kurye eşleştirme, canlı takip, bildirim) Ordering'e dokunmadan eklenebilmesini sağlar.
- Neye göre seçilir:
  - Komut: çok adım, sıra önemli, telafi karmaşık, akışın tek bir yerden görülmesi gerekiyor.
  - Olay: basit zincir, sık eklenen yeni dinleyiciler, ekiplerin özerkliği.
  - Gerçek projelerde ikisi birlikte kullanılır.
- Yapı: Her servisin bir komut topic'i ve bir olay topic'i var (`payment.commands`, `payment.events`...). Key `orderId`. Komutun şemasını alıcı belirler: `AuthorizePayment` `Payment.Contracts`'ta durur.

## Mülakat soruları

Cevap kalıbı: ne yaptım → neden → en kötü durumda ne olur ([../README.md](../README.md)).

**Orchestration ve orkestratörün yeri**
- "Neden orchestration, neden choreography değil?" → Akış çok adımlı, sırası ve telafisi önemli. Orchestration ile akış tek bir yerde yazılı; "sipariş hangi adımda?" tek bir yerden cevaplanıyor. Choreography'de akış servislere dağılır, kodu okuyarak görülemez. Bedeli şu: orkestratör kritik bir parça, çökerse saga ilerlemez. Ama durumu veritabanında olduğu için ayağa kalkınca kaldığı yerden devam eder.
- "Orkestratörü neden Ordering'e koydun?" → Sürecin sahibi olan servise koydum. Süreç siparişin yaşam döngüsü, sonucu Ordering'in verisi. Payment ve Restaurant akıştan habersiz kalıyor, böylece Payment sipariş dışı ödemelerde de aynen kullanılabilir.
- "Sagayı neden elle yazdın?" → Öğrenmek için: durumu saklama, tekrar gelen mesaj ve timeout'u bizzat çözmek istedim. Gerçek bir projede MassTransit ya da Temporal kullanırdım, çünkü bu işleri test edilmiş hâliyle veriyorlar.

**Provizyonlu ödeme**
- "Sipariş akışında ödemeyi ne zaman alıyorsun?" → Önce provizyon, restoran kabul edince tahsilat. Restoran parası güvence altına alınmamış bir sipariş için çalışmıyor; ret durumunda müşteri iade beklemiyor, sadece bloke kalkıyor. En kötü durumda restoran cevap vermez: 5 dakika sonra ret sayılır ve bloke kaldırılır.
- "Neden iki farklı timeout var?" → Provizyonu makine verir (1-2 sn), restoranın cevabını insan verir (dakikalar). Timeout, cevabı verenin doğasına göre seçilir.

**Tahsilat başarısız olursa**
- "Restoran kabul etti, tahsilat başarısız oldu. Ne yaparsın?" → Siparişi iptal etmem; para provizyonla zaten bloke. Geçici hatayı önce Polly, sonra saga artan aralıklarla tekrar dener. Kalıcı hatada ödeme "tahsil edilemedi" olarak işaretlenir ve alarm üretilir. En kötü durumda blokenin süresi (7 gün) dolar ve para platformdan gider. Bu nadir bir durum ve operasyon ekibine düşer; her hatanın otomatik bir telafisi olmaz.
- "Sağlayıcı çökükse sipariş hiç alınmamalı değil mi?" → Sipariş anında çökükse evet: provizyon başarısız olur ve sipariş iptal edilir. Tahsilat anında çökerse işlem zaten gerçekleşmiştir; sonraki bir çöküş, önceden verilmiş ödeme garantisini ortadan kaldırmaz.

**Saga'nın durumu**
- "Saga'nın durumunu nerede tutuyorsun?" → Ordering'de ayrı bir OrderSaga'da, Order ile aynı transaction'da. Order iş kurallarını, saga süreç takibini (adım, timeout, deneme) tutuyor. Aşama 4'te kurye adımı eklenince Order değişmiyor.

**Komut ve olay**
- "Saga'da komut mu kullanıyorsun, olay mı?" → İçeride komut, sonucu olay. Komut akışın kontrolünü orkestratörde tutar. Olay sayesinde yeni dinleyiciler yayınlayana dokunmadan eklenir. Sadece olay kullansaydım akış servislere dağılır ve choreography'ye dönüşürdü.
