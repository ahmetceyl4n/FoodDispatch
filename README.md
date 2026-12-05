# FoodDispatch

Getir/Yemeksepeti benzeri bir yemek siparişi ve kurye takip platformu. Sistem tasarımı, dağıtık sistemler ve DDD pratiği için geliştirilen, öğrenme amaçlı bir portföy projesi.

> Proje geliştirme aşamasında. Plan ve kilometre taşları: [docs/plan.md](docs/plan.md)

## Öne çıkanlar (hedeflenen)

- Bounded context'lere göre ayrılmış mikroservisler, servis içinde vertical slice + DDD
- Sipariş sagası, transactional outbox, idempotent tüketiciler
- Kafka ile yüksek hacimli kurye konum akışı, Redis GEO ile kurye eşleştirme
- Çok sunuculu WebSocket ile canlı kurye takibi
- Polly ile dayanıklılık, YARP gateway'de rate limiting ve load shedding
- Unit, integration, contract ve mimari testler; GitHub Actions ile CI/CD
- Kubernetes (Helm) ve Terraform ile Azure AKS'ye deployment

## Dokümantasyon

- [Proje planı](docs/plan.md)
- [Mimari karar kayıtları (ADR)](docs/adr/README.md)
