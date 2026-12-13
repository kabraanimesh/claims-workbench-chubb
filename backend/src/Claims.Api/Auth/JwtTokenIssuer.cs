using Claims.Api.Application.Interfaces;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Claims.Api.Auth;

internal sealed class JwtTokenIssuer(IOptions<JwtOptions> options, IClock clock) : ITokenIssuer
{
    private static readonly JsonWebTokenHandler Handler = new();

    public IssuedToken Issue(TokenSubject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        var o = options.Value;
        var now = clock.UtcNow;
        var expires = now.Add(o.Lifetime);

        var token = Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = o.Issuer,
            Audience = o.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(o.CreateSigningKey(), SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                [JwtClaimNames.Subject] = subject.UserId.ToString(),
                [JwtClaimNames.Username] = subject.Username,
                [JwtClaimNames.Name] = subject.DisplayName,
                [JwtClaimNames.Role] = subject.Role.ToString(),
                [JwtClaimNames.Market] = subject.MarketCode,
                ["jti"] = Guid.NewGuid().ToString("N"),
            },
        });
        return new IssuedToken(token, expires);
    }
}
