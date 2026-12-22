namespace Ordering.Domain.Orders;

public enum OrderStatus
{
    Placed,            // Sipariş verildi, ödeme henüz güvence altında değil
    PaymentAuthorized, // Provizyon alındı, restoran cevabı bekleniyor
    Confirmed,         // Restoran kabul etti (son durum)
    Cancelled,         // İptal edildi (son durum)
}
