using Claims.Api.Application.Common;
using Claims.Api.Application.Dtos.Auth;
using Claims.Api.Application.Dtos.Common;
using Claims.Api.Application.Interfaces;
using Claims.Api.Application.Mapping;
using Claims.Api.Application.Validators;
using Claims.Models.Entities;

namespace Claims.Api.Application.Services.Auth;

public interface IAuthService
{
    Task<Result<LoginResponseDto>> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken);

    Task<Result<CurrentUserDto>> GetCurrentUserAsync(CancellationToken cancellationToken);
}

internal sealed class AuthService(
    IUserRepository users,
    IPasswordVerifier passwords,
    ITokenIssuer tokens,
    IRequestContext caller) : IAuthService
{
    private static readonly Error InvalidCredentials = Error.Unauthorized("Invalid username or password.");

    public async Task<Result<LoginResponseDto>> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (RequestValidators.Validate(request) is { } invalid) return invalid;

        var user = await users.GetByUsernameAsync(request.Username.Trim().ToLowerInvariant(), cancellationToken).ConfigureAwait(false);
        // Always verify (against a dummy hash for unknown users) so timing doesn't reveal valid usernames.
        var passwordOk = passwords.Verify(user?.PasswordHash, request.Password);
        if (user is null || !passwordOk || !user.IsActive) return InvalidCredentials;

        var token = tokens.Issue(new TokenSubject(user.Id, user.Username, user.DisplayName, user.Role, user.MarketCode));
        return new LoginResponseDto(token.AccessToken, token.ExpiresAt, ToDto(user));
    }

    public async Task<Result<CurrentUserDto>> GetCurrentUserAsync(CancellationToken cancellationToken)
    {
        if (caller.UserId is not { } userId) return Error.Unauthorized("Sign in required.");
        var user = await users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        return user is { IsActive: true } ? ToDto(user) : Error.Unauthorized("This account is no longer active.");
    }

    private static CurrentUserDto ToDto(User user)
    {
        var currency = user.Market?.CurrencyCode ?? "";
        return new CurrentUserDto(
            user.Id, user.Username, user.DisplayName, user.Email, user.Role, user.MarketCode, user.Market?.Name ?? user.MarketCode,
            currency, CommonMapping.Money(user.ReserveAuthorityLimit, currency),
            user.Supervisor is { } s ? new UserSummaryDto(s.Id, s.DisplayName) : null);
    }
}
