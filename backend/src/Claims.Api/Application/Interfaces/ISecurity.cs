using Claims.Models.Enums;

namespace Claims.Api.Application.Interfaces;

public interface IPasswordVerifier
{
    /// <summary>
    /// Checks a password against a stored hash. Pass null for an unknown user: the same hashing work is done,
    /// so response time does not reveal which usernames exist.
    /// </summary>
    bool Verify(string? passwordHash, string password);
}

public sealed record TokenSubject(Guid UserId, string Username, string DisplayName, UserRole Role, string MarketCode);

public sealed record IssuedToken(string AccessToken, DateTimeOffset ExpiresAt);

/// <summary>Issues access tokens. Today a self-signed JWT; with SSO the IdP issues them instead (ADR 0009).</summary>
public interface ITokenIssuer
{
    IssuedToken Issue(TokenSubject subject);
}
