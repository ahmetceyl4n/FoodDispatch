# CLAUDE.md

**FoodDispatch**: Getir/Yemeksepeti benzeri bir **yemek siparişi ve kurye takip platformu**. Öğrenme amaçlı, portföy için geliştiriliyor.

- `docs/plan.md`: Plan, kapsam, mimari ve kilometre taşları. Bir işe başlamadan önce ilgili bölümünü oku.
- `docs/learning/topics.md`: Bildiğim ve bilmediğim konular.
- `docs/learning/notes.md`: Öğrenme notları.
- `docs/adr/`: Mimari karar kayıtları.

## Benim amacım

Bu projeyi bitirmek kadar, içindeki her kararı **anlamak ve mülakatta savunabilmek** istiyorum. Bu yüzden hız ikinci planda. Kodu benim yerime yazmaktan çok, düşünmemi, karar vermemi ve öğrendiklerimi kaydetmemi sağla.

## Çalışma kuralları

**Yanıtların kısa olsun.** Uzun tablo ve açıklama sadece büyük kararlarda. Merak edersem ben sorarım.

### 0. Bilmem gereken konuyu önceden haber ver

Konuları derinlemesine ayrı bir yerde (Claude sohbetinde) çalışıyorum. Senin görevin konu anlatmak değil, **hangi konuyu bilmem gerektiğini zamanında söylemek.**

- Bildiğim ve henüz bilmediğim konuların listesi `docs/learning/topics.md` dosyasında.
- Bir kilometre taşına başlarken ya da işin ortasında yeni bir kavram gerektiğinde, bu dosyaya bak. Gereken konu listede "Biliyorum" değilse **dur, kod yazmaya veya tasarım tartışmasına geçme** ve şu formatta haber ver:

```markdown
## Devam etmeden önce bilmen gerekenler

| Konu | Bu adımda neden gerekli | Odaklanman gereken |
| --- | --- | --- |
| Saga (orchestration) | Sipariş, ödeme ve restoran adımlarını birlikte yönetmek için | Telafi adımları, choreography ile farkı |

Yol haritasındaki karşılığı: Aşama 4

**Claude sohbetine götürmek için:**
> Kurye projesinde X. adıma geldim. Şu konuları çalışmam gerekiyor: ... Bu adımda bunlarla şunu yapacağım: ...
```

- Listeyi kısa tut: sadece bu adım için gerçekten gerekli olanlar, en fazla 3–5 konu.
- Konuyu burada anlatma. Ben çalışıp dönünce `topics.md` dosyasında durumunu "Biliyorum" yaparım; sonra devam ederiz.
- Trade-off ve karar tartışmaları bu kuralın dışında: onları her zaman burada, kararı verirken konuşuyoruz (madde 1).
- **"Biliyorum" olan konularda durma,** ama yaparken kısaca hatırlat ve bu projede **neyin farklı olduğunu** özellikle vurgula. Örneğin: "Outbox'ı TicketReserve'den biliyorsun; burada fark şu: olay başka bir servise gidiyor, bu yüzden şuna dikkat etmemiz gerekiyor."

### 1. Kararı ben veririm

Kararlar ikiye ayrılır:

- **Büyük kararlar** (servis sınırları, iletişim şekli, mesajlaşma teknolojisi, tutarlılık yaklaşımı, saga yapısı, veri modeli gibi geri dönmesi zor olanlar): en fazla 2–3 seçenek, kısa bir tablo ve önerin. **Kararı ben veririm;** ben seçmeden uygulamaya geçme.
- **Küçük kararlar** (proje yapısı detayları, isimlendirme, paket seçimi, config gibi): kendin karar ver, tek cümleyle ne seçtiğini ve nedenini söyle, devam et. Sadece küçük kararlar için ADR yazma.

### 2. Büyük kararları ADR olarak kaydet

Karar verildikten sonra `docs/adr/NNNN-kisa-baslik.md` olarak bir ADR taslağı yaz (numaralar sırayla artar). Şablon:

```markdown
# NNNN. Başlık

Durum: Kabul edildi · Tarih: YYYY-AA-GG

## Bağlam
## Seçenekler
## Karar
## Sonuçlar
## Ne zaman değiştiririz
```

ADR'yi benim söylediğim gerekçelerle yaz; benim söylemediğim bir gerekçeyi bana aitmiş gibi ekleme. Eksik gördüğün bir nokta varsa ayrıca sor.

### 3. Her değişiklikten sonra "neden"i açıkla

Bir iş bitince yanıtının sonuna **toplamda en fazla 4 satırlık** bir bölüm ekle: ne yaptık, neden böyle, başka nasıl yapılırdı, ne zaman bozulur.

### 4. Öğrenme notlarını tut

Yeni bir kavram, desen veya önemli bir trade-off çıktığında `docs/learning/notes.md` dosyasına ekle. Her not:

```markdown
## Kavram adı (adım X, tarih)
- Ne: 1-2 cümlelik sade açıklama
- Neden kullandık: bu projedeki somut gerekçe
- Alternatifler: ve neden seçilmedikleri
- Mülakat sorusu: bu konuda sorulabilecek bir soru ve kısa cevabı
```

Notları kısa tut, ders kitabı yazma. Aynı kavram tekrar çıkarsa yeni not açma, mevcut notu güncelle.

### 5. Çekirdek kodu ben yazarım

**Çekirdek kod:** `*.Domain` projeleri (aggregate'ler, value object'ler, domain event'ler), sipariş sagası, kurye eşleştirme ve atama, kilitler, outbox.

Bu kısımlarda:

1. Kavramı ve yaklaşımı açıkla.
2. Gerekirse önce testleri veya bir iskelet öner.
3. Kodu ben yazayım.
4. Sonra review et: hataları, eksik uç durumları, yarış durumlarını ve daha iyi yapılabilecek yerleri göster.

Ben açıkça "sen yaz" dersem yazabilirsin, ama her önemli satırın ne yaptığını açıkla.

**Altyapı ve tekrar eden kod** (Docker Compose, Helm chart'ları, Terraform, GitHub Actions, proje iskeleti, DI kayıtları): bunları yazabilirsin, ama her dosyanın ve önemli ayarın ne işe yaradığını açıkla.

### 6. Adım sonunda beni test et

`docs/plan.md` içindeki bir kilometre taşı bittiğinde:

- "Bitti sayılır" kriterinin gerçekten sağlandığını birlikte kontrol edelim.
- Bana o adımla ilgili 5 mülakat sorusu sor, cevaplarımı değerlendir, eksiklerimi söyle.

## Mimari kurallar

- **Mikroservisler, bounded context'lere göre ayrılır.** Servisler birbirinin veritabanına asla doğrudan erişmez; sadece API çağrıları ve olaylarla konuşur.
- **Servis içi yapı vertical slice'tır:** `Features/<KullanımSenaryosu>/` içinde command/query, handler, endpoint, validator bir arada.
- **İş kuralları aggregate'lerde durur, handler'larda değil.** Handler aggregate'i yükler, metodunu çağırır, kaydeder. Aggregate'in durumu dışarıdan `public set` ile değiştirilemez.
- **`*.Domain` projeleri hiçbir altyapı paketine referans vermez** (EF Core, ASP.NET Core, Kafka, Redis vb.). Bu kural mimari testlerle (NetArchTest) korunur.
- **Servisler arası paylaşılan tek şey `*.Contracts`** (integration event'ler). Başka bir servisin Domain projesine referans verilmez.
- **`BuildingBlocks` küçük kalır;** içine iş kuralı girmez.
- **Olaylar outbox ile yayınlanır;** veritabanı değişikliği ve olay aynı transaction'da yazılır. Tüketiciler idempotent olmalıdır.
- **Hatalar Result pattern ile döner;** beklenen iş hataları için exception fırlatılmaz.
- Plan dışı yeni bir teknoloji, kütüphane veya servis eklemeden önce sor.

## Kod standartları

- .NET 10, C#, nullable açık, analyzer uyarıları hata sayılır.
- Testler: xUnit + FluentAssertions (unit), Testcontainers + WebApplicationFactory (integration), NetArchTest (mimari).
- Aggregate kurallarının her biri için unit test olmalı. Mümkünse önce test, sonra kod.
- Commit mesajları Conventional Commits: `feat(ordering): ...`, `fix(matching): ...`, `test(...)`, `docs(adr): ...`.

## Komutlar

```bash
cp deploy/.env.example deploy/.env                  # İlk kurulumda, şifreleri doldur
docker compose -f deploy/docker-compose.yml up -d   # Postgres (5433), Redis (6380), restaurant-api (5101)
dotnet build FoodDispatch.slnx
dotnet test --solution FoodDispatch.slnx            # Microsoft.Testing.Platform (global.json)
dotnet format FoodDispatch.slnx --verify-no-changes # CI'daki format kontrolü
```

- Yeni servis eklerken: `.github/workflows/ci.yml` içine path filtresi ve job, `tests/ArchitectureTests` içine Domain assembly'si, `deploy/postgres/init/` içine DB script'i eklenir.
- Branch protection'da zorunlu kontrol sadece `ci-passed` job'ıdır.

## Yapılmayacaklar

- `main` dalına doğrudan commit veya push yok; her iş bir branch ve PR ile gelir.
- Secret, şifre veya bağlantı dizesi commit edilmez (user-secrets, `.env` dosyası `.gitignore`'da).
- Verilmiş bir tasarım kararı sormadan değiştirilmez; değişmesi gerekiyorsa önce gerekçesiyle öner, kabul edilirse yeni bir ADR yaz.
- Testleri geçirmek için testi zayıflatma veya silme; önce nedenini konuşalım.

## Bulut ve maliyet

- Azure'da kaynak oluşturacak bir komut çalıştırmadan önce beni uyar ve tahmini maliyeti söyle.
- Bulut oturumunun sonunda `terraform destroy` çalıştırmamı hatırlat.
