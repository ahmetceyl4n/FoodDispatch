namespace Ordering.Domain.Orders;

public enum CancellationReason
{
    PaymentFailed,
    RestaurantRejected,
    RestaurantTimeout,
}
