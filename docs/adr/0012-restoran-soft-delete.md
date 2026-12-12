# 0012. Restoran silme: soft delete (arşivleme)

Durum: Kabul edildi · Tarih: 2026-12-12

## Bağlam

Restoran servisinde restoranı kaldırmanın bir yolu yok. Adım 2'de siparişler, ödemeler ve ileride raporlar restorana referans verecek. Bir restoran kaldırıldığında bu geçmişin ne olacağına karar vermek gerekiyor.

## Seçenekler

- **A: Gerçekten sil (hard delete).** Satır ve menüsü veritabanından gider. Basit; ama geçmiş siparişlerde "bu restoran neydi?" sorusunun cevabı kaybolur ve geri alınamaz.
- **B: Arşivle (soft delete).** Restoran `IsArchived` olarak işaretlenir; listede çıkmaz, açılamaz, ama kayıt durur. Liste ve sorgulara "arşivlenmiş olmasın" şartı eklenir.

## Karar

**B: Arşivleme.**

- Soft delete iyi bir yöntem: geçmiş siparişler restoranı bulmaya devam eder.
- Geri alınabilir: yanlışlıkla arşivlenen restoran geri getirilir.

## Sonuçlar

- Aggregate'e `Archive` ve `Unarchive` eklenir. Arşivlenen restoran kapanır ve arşivdeyken açılamaz.
- Konuma göre liste arşivlenmiş restoranları göstermez.
- Silme endpoint'i `DELETE` değil, `POST /restaurants/{id}/archive` ve `/unarchive`: işlem bir durum değişikliği, kaydın yok olması değil.
- Tablo zamanla arşivlenmiş satırlarla büyür; restoran sayısı küçük olduğu için sorun değil.

## Ne zaman değiştiririz

- Yasal bir sebeple (KVKK gibi) verinin gerçekten silinmesi gerekirse: arşivin yanına ayrı bir kalıcı silme / anonimleştirme işlemi eklenir.
