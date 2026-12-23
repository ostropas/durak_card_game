using System.Security.Cryptography;
using System.Text;
using Durak.Domain;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Durak.Server;

internal sealed partial class IdTokenVerifier
{
    private const string FirebaseIssuer = "https://securetoken.google.com/";
    private const int GuidLength = 16;

    private readonly JsonWebTokenHandler _handler = new();
    private readonly BaseConfigurationManager _signingKeys;
    private readonly TokenValidationParameters _validation;
    private readonly ILogger<IdTokenVerifier> _logger;

    public IdTokenVerifier(string projectId, BaseConfigurationManager signingKeys, ILogger<IdTokenVerifier> logger)
    {
        _signingKeys = signingKeys;
        _validation = new TokenValidationParameters
        {
            ValidIssuer = FirebaseIssuer + projectId,
            ValidAudience = projectId,
            ConfigurationManager = signingKeys,
        };
        _logger = logger;
    }

    public static string MetadataAddress(string projectId)
    {
        return $"{FirebaseIssuer}{projectId}/.well-known/openid-configuration";
    }

    public async Task<bool> LoadKeysAsync(CancellationToken cancellationToken)
    {
        try
        {
            // The manager stops waiting for its turn on cancellation, but not a download it has started.
            await _signingKeys.GetBaseConfigurationAsync(cancellationToken).WaitAsync(cancellationToken);
            return true;
        }
        catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
        {
            LogNoKeys(exception);
            return false;
        }
    }

    public async Task<PlayerId?> VerifyAsync(string idToken)
    {
        var result = await _handler.ValidateTokenAsync(idToken, _validation);
        if (!result.IsValid)
        {
            // The type only: the message may quote the token.
            LogRefused(result.Exception.GetType().Name);
            return null;
        }

        return ToPlayerId(((JsonWebToken)result.SecurityToken).Subject);
    }

    [LoggerMessage(LogLevel.Error, "The keys that sign ID tokens are not available")]
    private partial void LogNoKeys(Exception exception);

    [LoggerMessage(LogLevel.Warning, "Refused an ID token: {Reason}")]
    private partial void LogRefused(string reason);

    private static PlayerId ToPlayerId(string firebaseUid)
    {
        return new PlayerId(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(firebaseUid)).AsSpan(0, GuidLength)));
    }
}
