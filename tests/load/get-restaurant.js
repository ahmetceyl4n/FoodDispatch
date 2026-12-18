// GET /restaurants/{id} yük testi: cache'li ve cache'siz yolu karşılaştırmak için (Adım 1 bitiş kriteri).
// Çalıştırma: tests/load/README.md
import http from 'k6/http';
import { check } from 'k6';

// Gateway üzerinden ölçülür (ADR-0015): istemcinin gerçekte izlediği yol.
const BASE_URL = __ENV.BASE_URL || 'http://localhost:5100';
// Seed edilen restoran sahibi hesabı (IdentitySeeder); şifre deploy/.env'deki SEED_USER_PASSWORD.
const OWNER_EMAIL = 'owner@fooddispatch.local';
const OWNER_PASSWORD = __ENV.SEED_USER_PASSWORD;

export const options = {
  vus: 50,            // aynı anda 50 sanal kullanıcı
  duration: '30s',
  thresholds: {
    http_req_failed: ['rate<0.01'],   // isteklerin %1'inden fazlası hata verirse test başarısız
  },
};

// Test başlamadan bir kez çalışır: restoran sahibi olarak login olur, 20 ürünlü açık bir restoran oluşturur.
// Yazma istekleri token ister; ölçülen GET isteği ise anonimdir (restoran detayı herkese açık).
export function setup() {
  if (!OWNER_PASSWORD) throw new Error('SEED_USER_PASSWORD verilmedi (README).');

  const login = http.post(`${BASE_URL}/auth/login`,
    JSON.stringify({ email: OWNER_EMAIL, password: OWNER_PASSWORD }),
    { headers: { 'Content-Type': 'application/json' } });
  if (login.status !== 200) throw new Error(`Login başarısız: ${login.status}`);

  const json = {
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${login.json('accessToken')}` },
  };
  const created = http.post(`${BASE_URL}/restaurants`,
    JSON.stringify({
      name: 'Yuk Testi', latitude: 41.0, longitude: 29.05,
      deliveryZone: [[29.0, 40.95], [29.1, 40.95], [29.1, 41.05], [29.0, 41.05], [29.0, 40.95]],
    }), json);
  if (created.status !== 201) throw new Error(`Restoran oluşturulamadı: ${created.status}`);
  const id = created.json('id');

  for (let i = 1; i <= 20; i++) {
    http.post(`${BASE_URL}/restaurants/${id}/menu-items`,
      JSON.stringify({ name: `Urun ${i}`, price: 50 + i }), json);
  }
  http.post(`${BASE_URL}/restaurants/${id}/open`, null, json);
  return { id, json };
}

// Her sanal kullanıcı süre boyunca bunu tekrar tekrar çalıştırır.
export default function (data) {
  const res = http.get(`${BASE_URL}/restaurants/${data.id}`);
  check(res, { 'status 200': (r) => r.status === 200 });
}

// Test bitince bir kez çalışır: oluşturulan restoran arşivlenir (soft delete, ADR-0012),
// böylece konuma göre listede birikmez.
export function teardown(data) {
  http.post(`${BASE_URL}/restaurants/${data.id}/archive`, null, data.json);
}
