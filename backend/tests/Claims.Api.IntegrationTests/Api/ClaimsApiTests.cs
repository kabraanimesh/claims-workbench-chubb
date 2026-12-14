using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Claims.Api.IntegrationTests.Infrastructure;
using Claims.Api.Application.Dtos.Auth;
using Claims.Api.Application.Dtos.Claims;
using Claims.Api.Application.Dtos.Common;
using Claims.Api.Http;
using Claims.Api.Application.Dtos.Reserves;
using Claims.Api.Domain.Rules;
using Claims.Models.Enums;

namespace Claims.Api.IntegrationTests.Api;

// These tests use GB/IE users and claims; PersistenceTests pick the first claims by number (AU), so they don't collide.
[Collection(PostgresDatabase.Name)]
public class ClaimsApiTests(PostgresFixture fixture)
{
    [Fact]
    public async Task Everything_except_login_and_health_needs_a_token()
    {
        var anonymous = fixture.Api.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/claims")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync("/health/ready")).StatusCode);

        var badLogin = await anonymous.PostAsJsonAsync("/api/v1/auth/login", new LoginRequestDto("gb.adjuster1", "wrong"), ApiClient.Json);
        Assert.Equal(HttpStatusCode.Unauthorized, badLogin.StatusCode);
        Assert.Equal("application/problem+json", badLogin.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Me_returns_the_signed_in_user()
    {
        var (client, user) = await fixture.SignInAsync("ie.adjuster1");

        var me = await (await client.GetAsync("/api/v1/me")).ReadAsync<CurrentUserDto>();

        Assert.Equal(user.Id, me.Id);
        Assert.Equal(UserRole.Adjuster, me.Role);
        Assert.Equal("EUR", me.Currency);
        Assert.NotNull(me.Supervisor);
    }

    [Fact]
    public async Task The_caseload_is_the_callers_own_and_honours_filters_and_sorting()
    {
        var (client, user) = await fixture.SignInAsync("gb.adjuster2");

        var all = await (await client.GetAsync("/api/v1/claims?view=All&pageSize=100")).ReadAsync<CaseloadPageDto>();
        Assert.All(all.Items, c => Assert.Equal(user.DisplayName, c.AssignedAdjusterName));
        Assert.Equal(all.Counts.All, all.TotalCount);
        Assert.True(all.Counts.MyActions + all.Counts.WaitingOnOthers <= all.Counts.All);

        var inReview = await (await client.GetAsync("/api/v1/claims?view=All&status=InReview&status=AwaitingInfo")).ReadAsync<CaseloadPageDto>();
        Assert.NotEmpty(inReview.Items);
        Assert.All(inReview.Items, c => Assert.Contains(c.Status, new[] { ClaimStatus.InReview, ClaimStatus.AwaitingInfo }));

        var mine = await (await client.GetAsync("/api/v1/claims?view=MyActions&pageSize=100")).ReadAsync<CaseloadPageDto>();
        Assert.All(mine.Items, c => Assert.Equal(PendingWith.Adjuster, c.PendingWith));
        Assert.All(mine.Items, c => Assert.NotEqual(ClaimStatus.Closed, c.Status));

        var breached = await (await client.GetAsync("/api/v1/claims?view=All&sla=Breached&pageSize=100")).ReadAsync<CaseloadPageDto>();
        Assert.All(breached.Items, c => Assert.Equal(SlaState.Breached, c.SlaState));

        var byPriority = await (await client.GetAsync("/api/v1/claims?view=All&sortBy=Priority&sortDirection=Desc&pageSize=100")).ReadAsync<CaseloadPageDto>();
        var ranks = byPriority.Items.Select(c => (int)c.Priority).ToList();
        Assert.Equal(ranks.OrderByDescending(r => r), ranks);

        // The default sort is next action due; closed claims have none, so they come last in both directions.
        foreach (var direction in new[] { "Asc", "Desc" })
        {
            var bySla = await (await client.GetAsync($"/api/v1/claims?view=All&sortBy=SlaDueAt&sortDirection={direction}&pageSize=100"))
                .ReadAsync<CaseloadPageDto>();
            Assert.Contains(bySla.Items, c => c.Status == ClaimStatus.Closed);
            var closedFlags = bySla.Items.Select(c => c.Status == ClaimStatus.Closed).ToList();
            Assert.Equal(closedFlags.OrderBy(closed => closed), closedFlags);
        }

        var target = all.Items[0];
        var search = await (await client.GetAsync($"/api/v1/claims?view=All&q={target.ClaimNumber.ToLowerInvariant()}")).ReadAsync<CaseloadPageDto>();
        Assert.Equal(target.Id, Assert.Single(search.Items).Id);
    }

    [Fact]
    public async Task Bad_query_parameters_return_validation_problems()
    {
        var (client, _) = await fixture.SignInAsync("gb.adjuster2");

        var response = await client.GetAsync("/api/v1/claims?pageSize=500");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("pageSize", out _));
        Assert.Equal("validation.failed", problem.RootElement.GetProperty("code").GetString());
        Assert.True(problem.RootElement.TryGetProperty("correlationId", out _));
    }

    [Fact]
    public async Task A_transition_needs_the_current_etag_and_appears_on_the_timeline()
    {
        var (client, user) = await fixture.SignInAsync("gb.adjuster2");
        var registered = await (await client.GetAsync("/api/v1/claims?view=MyActions&status=Registered&sortBy=ClaimNumber&sortDirection=Desc"))
            .ReadAsync<CaseloadPageDto>();
        var claimId = registered.Items[0].Id;
        var url = $"/api/v1/claims/{claimId}/transitions";

        var get = await client.GetAsync($"/api/v1/claims/{claimId}");
        var etag = get.Headers.ETag!.Tag;
        Assert.True((await get.ReadAsync<ClaimDetailDto>()).CanEdit);

        Assert.Equal(HttpStatusCode.PreconditionRequired, (await client.PostJsonAsync(url, new TransitionRequestDto(ClaimStatus.InReview, null))).StatusCode);

        var moved = await client.PostJsonAsync(url, new TransitionRequestDto(ClaimStatus.InReview, null), etag);
        var detail = await moved.ReadAsync<ClaimDetailDto>();
        Assert.Equal(ClaimStatus.InReview, detail.Status);
        Assert.NotEqual(etag, moved.Headers.ETag!.Tag);

        var stale = await client.PostJsonAsync(url, new TransitionRequestDto(ClaimStatus.AwaitingInfo, "Need photos"), etag);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);

        var timeline = await (await client.GetAsync($"/api/v1/claims/{claimId}/timeline")).ReadAsync<TimelinePageDto>();
        var latest = timeline.Items[0];
        Assert.Equal("ClaimStatusChanged", latest.Action);
        Assert.Equal(user.Id, latest.Actor.Id);
        Assert.Equal("Status changed from Registered to In review", latest.Summary);
    }

    [Fact]
    public async Task Adjusters_cannot_see_other_markets_claims()
    {
        var (gb, _) = await fixture.SignInAsync("gb.adjuster1");
        var (fr, _) = await fixture.SignInAsync("fr.adjuster1");
        var gbClaim = (await (await gb.GetAsync("/api/v1/claims?view=All&pageSize=1")).ReadAsync<CaseloadPageDto>()).Items[0];

        Assert.Equal(HttpStatusCode.NotFound, (await fr.GetAsync($"/api/v1/claims/{gbClaim.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fr.GetAsync($"/api/v1/claims/{gbClaim.Id}/timeline")).StatusCode);
    }

    [Fact]
    public async Task Notes_are_added_and_show_on_the_timeline()
    {
        var (client, user) = await fixture.SignInAsync("ie.adjuster2");
        var claimId = (await (await client.GetAsync("/api/v1/claims?view=All&pageSize=1")).ReadAsync<CaseloadPageDto>()).Items[0].Id;

        var created = await client.PostJsonAsync($"/api/v1/claims/{claimId}/notes", new AddNoteRequestDto("Spoke to the garage."));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var note = await created.ReadAsync<NoteDto>();
        Assert.Equal(user.DisplayName, note.CreatedBy.DisplayName);

        var notes = await (await client.GetAsync($"/api/v1/claims/{claimId}/notes")).ReadAsync<List<NoteDto>>();
        Assert.Equal(note.Id, notes[0].Id);
        Assert.Equal(user.DisplayName, notes[0].CreatedBy.DisplayName);
        Assert.Equal(notes.OrderByDescending(n => n.CreatedAt), notes);

        var (otherMarket, _) = await fixture.SignInAsync("gb.adjuster1");
        Assert.Equal(HttpStatusCode.NotFound, (await otherMarket.GetAsync($"/api/v1/claims/{claimId}/notes")).StatusCode);

        var timeline = await (await client.GetAsync($"/api/v1/claims/{claimId}/timeline?limit=1")).ReadAsync<TimelinePageDto>();
        Assert.Equal("NoteAdded", Assert.Single(timeline.Items).Action);
    }

    [Fact]
    public async Task A_supervisor_approves_a_reserve_change_and_the_claim_returns_to_the_adjuster()
    {
        var (supervisor, _) = await fixture.SignInAsync("sup.uki");
        var waiting = await (await supervisor.GetAsync("/api/v1/claims?view=MyActions&pageSize=100")).ReadAsync<CaseloadPageDto>();
        Assert.NotEmpty(waiting.Items);
        Assert.All(waiting.Items, c => Assert.Equal(PendingWith.Supervisor, c.PendingWith));

        var claim = await (await supervisor.GetAsync($"/api/v1/claims/{waiting.Items[^1].Id}")).ReadAsync<ClaimDetailDto>();
        Assert.False(claim.CanEdit); // supervisors decide reserves, they don't work the claim
        var change = Assert.Single(claim.Financials.PendingChanges);

        var (adjuster, _) = await fixture.SignInAsync("gb.adjuster1");
        var byAdjuster = await adjuster.PostJsonAsync($"/api/v1/reserves/{change.Id}/approve", new ReserveDecisionRequestDto(null));
        Assert.Equal(HttpStatusCode.Forbidden, byAdjuster.StatusCode);

        var approved = await (await supervisor.PostJsonAsync($"/api/v1/reserves/{change.Id}/approve", new ReserveDecisionRequestDto("Estimate is reasonable")))
            .ReadAsync<ReserveDecisionDto>();
        Assert.Equal(ReserveStatus.Approved, approved.Status);
        Assert.Equal(PendingWith.Adjuster, approved.ClaimPendingWith);

        var again = await supervisor.PostJsonAsync($"/api/v1/reserves/{change.Id}/approve", new ReserveDecisionRequestDto(null));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        var after = await (await supervisor.GetAsync($"/api/v1/claims/{claim.Id}")).ReadAsync<ClaimDetailDto>();
        Assert.Empty(after.Financials.PendingChanges);
        Assert.Equal(claim.Version + 1, after.Version);
    }

    [Fact]
    public async Task An_over_limit_reserve_waits_for_the_supervisor_and_comes_back_when_approved()
    {
        var (adjuster, user) = await fixture.SignInAsync("ie.adjuster1");
        var mine = await (await adjuster.GetAsync("/api/v1/claims?view=MyActions&status=InReview&pageSize=100")).ReadAsync<CaseloadPageDto>();
        var claimId = mine.Items.Last(c => !c.HasPendingReserve).Id;
        var claimResponse = await adjuster.GetAsync($"/api/v1/claims/{claimId}");
        var claim = await claimResponse.ReadAsync<ClaimDetailDto>();
        var ledger = await (await adjuster.GetAsync($"/api/v1/claims/{claimId}/reserves")).ReadAsync<ReserveLedgerDto>();
        Assert.True(ledger.CanChange);
        Assert.Equal(user.ReserveAuthorityLimit, ledger.AuthorityLimit);

        // Take the claim's total incurred 100 above the adjuster's limit through its first category.
        var category = ledger.Categories[0];
        var current = Money(claim.Financials.Categories.FirstOrDefault(c => c.Category == category)?.ApprovedReserve);
        var newAmount = current + Money(ledger.AuthorityLimit) - Money(claim.Financials.ApprovedReserve) + 100m;
        var url = $"/api/v1/claims/{claimId}/reserves";
        var request = new ReserveChangeRequestDto(category, newAmount, "Engineer's report raised the estimate");

        Assert.Equal(HttpStatusCode.PreconditionRequired, (await adjuster.PostJsonAsync(url, request)).StatusCode);
        var response = await adjuster.PostJsonAsync(url, request, claimResponse.Headers.ETag!.Tag);
        var result = await response.ReadAsync<ReserveChangeResultDto>();
        Assert.Equal(ReserveStatus.PendingApproval, result.Status);
        Assert.Equal(PendingWith.Supervisor, result.Claim.PendingWith);
        Assert.Equal(claim.Version + 1, result.Claim.Version);
        Assert.Equal(ETags.For(result.Claim.Version), response.Headers.ETag!.Tag);

        var myActions = await (await adjuster.GetAsync("/api/v1/claims?view=MyActions&pageSize=100")).ReadAsync<CaseloadPageDto>();
        var waiting = await (await adjuster.GetAsync("/api/v1/claims?view=WaitingOnOthers&pageSize=100")).ReadAsync<CaseloadPageDto>();
        Assert.DoesNotContain(myActions.Items, c => c.Id == claimId);
        Assert.Contains(waiting.Items, c => c.Id == claimId);

        var (supervisor, boss) = await fixture.SignInAsync("sup.uki");
        await (await supervisor.PostJsonAsync($"/api/v1/reserves/{result.Id}/approve", new ReserveDecisionRequestDto("Report checked"))).ReadAsync<ReserveDecisionDto>();

        var back = await (await adjuster.GetAsync("/api/v1/claims?view=MyActions&pageSize=100")).ReadAsync<CaseloadPageDto>();
        Assert.Contains(back.Items, c => c.Id == claimId);
        var entry = (await (await adjuster.GetAsync(url)).ReadAsync<ReserveLedgerDto>()).Entries[0];
        Assert.Equal(result.Id, entry.Id);
        Assert.Equal(ReserveStatus.Approved, entry.Status);
        Assert.Equal(user.DisplayName, entry.RequestedBy.DisplayName);
        Assert.Equal(boss.DisplayName, entry.DecidedBy!.DisplayName);
        Assert.Equal("Report checked", entry.DecisionNote);
    }

    [Fact]
    public async Task A_reserve_within_authority_is_approved_at_once_and_others_only_read_the_ledger()
    {
        var (adjuster, _) = await fixture.SignInAsync("ie.adjuster1");
        var claimId = (await (await adjuster.GetAsync("/api/v1/claims?view=MyActions&status=InReview&pageSize=100")).ReadAsync<CaseloadPageDto>())
            .Items.First(c => !c.HasPendingReserve).Id;
        var claimResponse = await adjuster.GetAsync($"/api/v1/claims/{claimId}");
        var claim = await claimResponse.ReadAsync<ClaimDetailDto>();
        var category = claim.Financials.Categories.First(c => Money(c.ApprovedReserve) > Money(c.Paid) + 10m);
        var url = $"/api/v1/claims/{claimId}/reserves";

        var lowered = await (await adjuster.PostJsonAsync(url, new ReserveChangeRequestDto(category.Category, Money(category.ApprovedReserve) - 10m, "Estimate came in lower"),
            claimResponse.Headers.ETag!.Tag)).ReadAsync<ReserveChangeResultDto>();
        Assert.Equal(ReserveStatus.Approved, lowered.Status);
        Assert.Equal(Money(claim.Financials.ApprovedReserve) - 10m, Money(lowered.Claim.Financials.ApprovedReserve));

        var timeline = await (await adjuster.GetAsync($"/api/v1/claims/{claimId}/timeline?limit=1")).ReadAsync<TimelinePageDto>();
        Assert.Equal("ReserveSet", timeline.Items[0].Action);

        var (colleague, _) = await fixture.SignInAsync("ie.adjuster2");
        var theirs = await (await colleague.GetAsync(url)).ReadAsync<ReserveLedgerDto>();
        Assert.False(theirs.CanChange);
        Assert.Null(theirs.AuthorityLimit);
        var refused = await colleague.PostJsonAsync(url, new ReserveChangeRequestDto(category.Category, 1m, "x"), ETags.For(lowered.Claim.Version));
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
    }

    private static decimal Money(MoneyDto? money) =>
        money is null ? 0m : decimal.Parse(money.Amount, System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public async Task Correlation_ids_are_echoed()
    {
        var client = fixture.Api.CreateClient();
        client.DefaultRequestHeaders.Add("X-Correlation-Id", "trace-me-123");

        var response = await client.GetAsync("/health/live");

        Assert.Equal("trace-me-123", response.Headers.GetValues("X-Correlation-Id").Single());
    }
}
