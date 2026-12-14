using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Claims.Api.IntegrationTests.Infrastructure;
using Claims.Api.Application.Dtos.Auth;
using Claims.Api.Application.Dtos.Claims;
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
    public async Task Correlation_ids_are_echoed()
    {
        var client = fixture.Api.CreateClient();
        client.DefaultRequestHeaders.Add("X-Correlation-Id", "trace-me-123");

        var response = await client.GetAsync("/health/live");

        Assert.Equal("trace-me-123", response.Headers.GetValues("X-Correlation-Id").Single());
    }
}
