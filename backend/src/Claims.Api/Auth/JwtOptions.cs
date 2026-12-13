using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Claims.Api.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Auth:Jwt";

    public string Issuer { get; set; } = "claims-workbench";
    public string Audience { get; set; } = "claims-workbench";
    /// <summary>HMAC key, at least 32 bytes. Development value in appsettings; elsewhere from a secret store.</summary>
    public string SigningKey { get; set; } = "";
    /// <summary>One working day; no refresh tokens yet (known gap).</summary>
    public TimeSpan Lifetime { get; set; } = TimeSpan.FromHours(8);

    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));

    public void Validate()
    {
        if (Encoding.UTF8.GetByteCount(SigningKey) < 32)
        {
            throw new InvalidOperationException($"{SectionName}:SigningKey must be at least 32 bytes. Set it via configuration or a secret store.");
        }
    }
}

/// <summary>Claim names in our tokens (kept short and standard; inbound claim mapping is off).</summary>
public static class JwtClaimNames
{
    public const string Subject = "sub";
    public const string Username = "preferred_username";
    public const string Name = "name";
    public const string Role = "role";
    public const string Market = "market";
}

/// <summary>Role names for [Authorize(Roles = ...)] (strings, so controllers don't reference the Models enums).</summary>
public static class Roles
{
    public const string Adjuster = "Adjuster";
    public const string Supervisor = "Supervisor";
}
