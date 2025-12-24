namespace PaymentsService.Messaging;

/// <summary>
/// класс RoutingKeys
/// </summary>
public static class RoutingKeys
{
    public const string OrderPaymentRequested = "order.payment.requested";
    public const string PaymentSucceeded = "payment.succeeded";
    public const string PaymentFailed = "payment.failed";
}