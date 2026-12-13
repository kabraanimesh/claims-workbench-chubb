using Claims.Api.Application.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace Claims.Api.Infrastructure.Security;

/// <summary>ASP.NET Core Identity's PBKDF2 hasher (the format the seeder writes).</summary>
internal sealed class PasswordVerifier : IPasswordVerifier
{
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly Lazy<string> DummyHash = new(() => Hasher.HashPassword(new object(), Guid.NewGuid().ToString()));

    public bool Verify(string? passwordHash, string password)
    {
        var result = Hasher.VerifyHashedPassword(new object(), passwordHash ?? DummyHash.Value, password);
        return passwordHash is not null && result != PasswordVerificationResult.Failed;
    }
}
