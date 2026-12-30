using System.Security.Claims;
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
        _validation = ValidationOf(projectId, signingKeys);
        _logger = logger;
    }

    public static string MetadataAddress(string projectId)
    {
        return $"{FirebaseIssuer}{projectId}/.well-known/openid-configuration";
    }

    public static TokenValidationParameters ValidationOf(string projectId, BaseConfigurationManager signingKeys)
    {
        return new TokenValidationParameters
        {
            ValidIssuer = FirebaseIssuer + projectId,
            ValidAudience = projectId,
            ConfigurationManager = signingKeys,
        };
    }

    public static PlayerId PlayerOf(ClaimsPrincipal user)
    {
        return ToPlayerId(user.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? throw new InvalidOperationException("The user has no Firebase user id."));
    }

    public async Task<bool> LoadKeysAsync(CancellationToken deadline, CancellationToken aborted)
    {
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(deadline, aborted);
        try
        {
            // The manager stops waiting for its turn on cancellation, but not a download it has started.
            await _signingKeys.GetBaseConfigurationAsync(ended.Token).WaitAsync(ended.Token);
            return true;
        }
        catch (Exception) when (aborted.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
        {
            LogNoKeys(exception);
            return false;
        }
    }

    public async Task<VerifiedPlayer?> VerifyAsync(string idToken)
    {
        var result = await _handler.ValidateTokenAsync(idToken, _validation);
        if (!result.IsValid)
        {
            // The type only: the message may quote the token.
            LogRefused(result.Exception.GetType().Name);
            return null;
        }

        var firebaseUid = ((JsonWebToken)result.SecurityToken).Subject;
        return new VerifiedPlayer(ToPlayerId(firebaseUid), firebaseUid);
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
