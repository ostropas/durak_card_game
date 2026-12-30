using System.Text.Json;
using Durak.Contracts;
using Durak.Domain;
using Durak.Persistence;

namespace Durak.Server;

internal sealed class TestPaymentVerifier : IPaymentVerifier
{
    private static readonly JsonSerializerOptions ProofOptions = new(JsonSerializerDefaults.Web) { RespectRequiredConstructorParameters = true };

    public PaymentStore Store => PaymentStore.Test;

    public Task<VerifiedPayment?> VerifyAsync(string proof, CancellationToken cancellationToken)
    {
        return Task.FromResult(Read(proof) is { } paid ? new VerifiedPayment(paid.TransactionId.ToString(), paid.OfferId, new PlayerId(paid.PlayerId)) : null);
    }

    private static TestPayment? Read(string proof)
    {
        try
        {
            return JsonSerializer.Deserialize<TestPayment>(proof, ProofOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
