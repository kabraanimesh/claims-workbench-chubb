using Claims.Api.Application.Common;
using Claims.Api.Application.Dtos.Auth;
using Claims.Api.Application.Interfaces;
using Claims.Api.Application.Services.Auth;
using Claims.Api.Application.Services.Claims;
using Claims.UnitTests.Application.Fakes;

namespace Claims.UnitTests.Application;

public class AuthServiceTests
{
    private readonly RecordingVerifier _verifier = new();

    private AuthService Service(params Models.Entities.User[] users) =>
        new(new InMemoryUsers(users), _verifier, new StubIssuer(), new FakeCaller());

    [Fact]
    public async Task Unknown_users_get_the_same_answer_and_the_same_password_work()
    {
        var result = await Service().LoginAsync(new LoginRequestDto("nobody", "secret"), default);

        Assert.Equal(ErrorType.Unauthorized, result.Error!.Type);
        Assert.Equal([null], _verifier.HashesChecked); // hashing still ran (against a dummy)
    }

    [Fact]
    public async Task Inactive_users_cannot_sign_in()
    {
        var user = TestData.Adjuster();
        user.IsActive = false;

        var result = await Service(user).LoginAsync(new LoginRequestDto(user.Username, "right"), default);

        Assert.Equal(ErrorType.Unauthorized, result.Error!.Type);
    }

    [Fact]
    public async Task Usernames_are_trimmed_and_case_insensitive()
    {
        var user = TestData.Adjuster();

        var result = await Service(user).LoginAsync(new LoginRequestDto($"  {user.Username.ToUpperInvariant()} ", "right"), default);

        Assert.True(result.IsSuccess);
        Assert.Equal($"token-for-{user.Username}", result.Value.AccessToken);
        Assert.Equal("GBP", result.Value.User.Currency);
        Assert.Equal("25000.00", result.Value.User.ReserveAuthorityLimit.Amount);
    }

    private sealed class RecordingVerifier : IPasswordVerifier
    {
        public List<string?> HashesChecked { get; } = [];

        public bool Verify(string? passwordHash, string password)
        {
            HashesChecked.Add(passwordHash);
            return passwordHash is not null && password == "right";
        }
    }

    private sealed class StubIssuer : ITokenIssuer
    {
        public IssuedToken Issue(TokenSubject subject) => new($"token-for-{subject.Username}", DateTimeOffset.UnixEpoch);
    }
}

public class TimelineServiceTests
{
    private readonly Models.Entities.User _adjuster = TestData.Adjuster();

    [Fact]
    public async Task Pages_with_a_cursor_and_summarises_entries()
    {
        var claim = TestData.Claim(_adjuster);
        var start = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
        var rows = Enumerable.Range(1, 3)
            .Select(i => new TimelineRow(i, start.AddHours(i), _adjuster.Id, "Alex Adjuster", "Adjuster", "ClaimStatusChanged", "Claim",
                claim.Id.ToString(), null, """{"Status":"InReview"}""", """{"Status":"AwaitingInfo"}"""))
            .Reverse()
            .ToList();
        var queries = new ListTimeline(rows);
        var service = new TimelineService(new InMemoryClaims(claim), queries, FakeCaller.As(_adjuster));

        var first = (await service.GetAsync(claim.Id, null, 2, default)).Value;
        var second = (await service.GetAsync(claim.Id, first.NextCursor, 2, default)).Value;

        Assert.Equal([3L, 2L], first.Items.Select(i => i.Id));
        Assert.Equal("Status changed from In review to Awaiting info", first.Items[0].Summary);
        Assert.Equal([1L], second.Items.Select(i => i.Id));
        Assert.Null(second.NextCursor);
    }

    [Fact]
    public async Task A_garbled_cursor_is_a_validation_error()
    {
        var claim = TestData.Claim(_adjuster);
        var service = new TimelineService(new InMemoryClaims(claim), new ListTimeline([]), FakeCaller.As(_adjuster));

        var result = await service.GetAsync(claim.Id, "not-a-cursor", null, default);

        Assert.Equal(ErrorType.Validation, result.Error!.Type);
    }

    private sealed class ListTimeline(List<TimelineRow> rows) : ITimelineQueries
    {
        public Task<IReadOnlyList<TimelineRow>> GetAsync(Guid claimId, TimelineCursor? before, int take, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<TimelineRow>>(rows
                .Where(r => before is null || r.OccurredAt < before.OccurredAt || (r.OccurredAt == before.OccurredAt && r.Id < before.Id))
                .Take(take).ToList());
    }
}
