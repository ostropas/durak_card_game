using System;

namespace Durak.Contracts
{
    /// <summary>What a payment in the <see cref="PaymentStore.Test"/> store proves.</summary>
    /// <param name="TransactionId">Names the payment: the same id is paid out once.</param>
    /// <param name="OfferId">The <see cref="ShopOffer.Id"/> that was paid for.</param>
    /// <param name="PlayerId">The player who paid and gets the crystals.</param>
    public sealed record TestPayment(
        Guid TransactionId,
        string OfferId,
        Guid PlayerId);
}
