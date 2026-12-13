using Claims.Api.Application.Dtos.Common;
using Claims.Models.Enums;

namespace Claims.Api.Application.Dtos.Auth;

public sealed record LoginRequestDto(string Username, string Password);

public sealed record LoginResponseDto(string AccessToken, DateTimeOffset ExpiresAt, CurrentUserDto User);

public sealed record CurrentUserDto(
    Guid Id,
    string Username,
    string DisplayName,
    string Email,
    UserRole Role,
    string MarketCode,
    string MarketName,
    string Currency,
    MoneyDto ReserveAuthorityLimit,
    UserSummaryDto? Supervisor);
