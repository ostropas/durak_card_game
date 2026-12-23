using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Durak.Server.IntegrationTests.Support;

internal sealed class IdTokens : IDisposable
{
    public const string ProjectId = "test-project";
    public const string Issuer = "https://securetoken.google.com/" + ProjectId;

    private readonly RSA _rsa = RSA.Create(2048);
    private readonly RSA _foreignRsa = RSA.Create(2048);

    public BaseConfigurationManager PublicKeys
    {
        get
        {
            var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
            configuration.SigningKeys.Add(new RsaSecurityKey(_rsa.ExportParameters(false)) { KeyId = "test" });
            return new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
        }
    }

    public string Issue(string uid, string issuer = Issuer, string audience = ProjectId, TimeSpan? expiresIn = null, SigningCredentials? signedWith = null)
    {
        var expires = DateTime.UtcNow + (expiresIn ?? TimeSpan.FromHours(1));
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Claims = new Dictionary<string, object> { ["sub"] = uid },
            IssuedAt = expires - TimeSpan.FromHours(1),
            NotBefore = expires - TimeSpan.FromHours(1),
            Expires = expires,
            SigningCredentials = signedWith ?? new SigningCredentials(new RsaSecurityKey(_rsa) { KeyId = "test" }, SecurityAlgorithms.RsaSha256),
        });
    }

    public string IssueWithForeignKey(string uid)
    {
        return Issue(uid, signedWith: new SigningCredentials(new RsaSecurityKey(_foreignRsa) { KeyId = "test" }, SecurityAlgorithms.RsaSha256));
    }

    // The public key is known to everyone, so it must not be accepted as a shared secret.
    public string IssueSignedWithThePublicKey(string uid)
    {
        var secret = new SymmetricSecurityKey(_rsa.ExportSubjectPublicKeyInfo()) { KeyId = "test" };
        return Issue(uid, signedWith: new SigningCredentials(secret, SecurityAlgorithms.HmacSha256));
    }

    public static string IssueUnsigned(string uid)
    {
        var claims = $$"""{"iss":"{{Issuer}}","aud":"{{ProjectId}}","sub":"{{uid}}","exp":{{DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds()}}}""";
        return $"{Base64UrlEncoder.Encode("""{"alg":"none"}""")}.{Base64UrlEncoder.Encode(claims)}.";
    }

    public void Dispose()
    {
        _rsa.Dispose();
        _foreignRsa.Dispose();
    }
}
