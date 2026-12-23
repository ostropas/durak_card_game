using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Durak.Server.IntegrationTests.Support;

internal sealed class KeyServer(Func<Task<string>> answer) : IDocumentRetriever
{
    private readonly TaskCompletionSource _asked = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task Asked => _asked.Task;

    public BaseConfigurationManager Keys => new ConfigurationManager<OpenIdConnectConfiguration>(IdTokens.Issuer, new OpenIdConnectConfigurationRetriever(), this);

    public Task<string> GetDocumentAsync(string address, CancellationToken cancel)
    {
        _asked.TrySetResult();
        return answer();
    }
}
