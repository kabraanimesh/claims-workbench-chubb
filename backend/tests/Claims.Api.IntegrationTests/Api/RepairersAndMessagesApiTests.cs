using System.Net;
using System.Net.Http.Json;
using Claims.Api.Application.Dtos.Claims;
using Claims.Api.Application.Dtos.Partners;
using Claims.Api.Domain.Rules;
using Claims.Api.Infrastructure.Outbox;
using Claims.Api.IntegrationTests.Infrastructure;
using Claims.Models.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace Claims.Api.IntegrationTests.Api;

[Collection(PostgresDatabase.Name)]
public class RepairersAndMessagesApiTests(PostgresFixture fixture)
{
    private async Task<(HttpClient Client, ClaimDetailDto Claim)> MyOpenClaimAsync(string username, int index = 0)
    {
        var (client, _) = await fixture.SignInAsync(username);
        var page = await (await client.GetAsync("/api/v1/claims?view=MyActions&pageSize=20")).ReadAsync<CaseloadPageDto>();
        var open = page.Items.Where(c => c.Status is not (ClaimStatus.Closed or ClaimStatus.Declined)).ElementAt(index);
        return (client, await (await client.GetAsync($"/api/v1/claims/{open.Id}")).ReadAsync<ClaimDetailDto>());
    }

    private static async Task<RepairerDto> AssignAnotherRepairerAsync(HttpClient client, ClaimDetailDto claim)
    {
        var specialism = RepairerRules.SpecialismFor(claim.LineOfBusiness);
        var repairers = await (await client.GetAsync($"/api/v1/repairers?market={claim.MarketCode}&specialism={specialism}")).ReadAsync<List<RepairerDto>>();
        Assert.All(repairers, r => Assert.True(r.MarketCode == claim.MarketCode && RepairerRules.Serves(r.Specialism, specialism)));
        var current = (await (await client.GetAsync($"/api/v1/claims/{claim.Id}")).ReadAsync<ClaimDetailDto>()).CurrentRepair?.RepairerId;
        var repairer = repairers.First(r => r.Id != current);

        var assigned = await client.PostJsonAsync($"/api/v1/claims/{claim.Id}/repair-assignments", new AssignRepairerRequestDto(repairer.Id));
        Assert.True(assigned.StatusCode == HttpStatusCode.Created, await assigned.Content.ReadAsStringAsync());
        return repairer;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, Guid claimId, string key, string subject = "Estimate please")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/claims/{claimId}/messages")
        {
            Content = JsonContent.Create(new SendMessageRequestDto(subject, "Please send your estimate for the repair."), options: ApiClient.Json),
        };
        request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request);
    }

    private static async Task<MessageDto> MessageAsync(HttpClient client, Guid claimId, Guid messageId) =>
        (await (await client.GetAsync($"/api/v1/claims/{claimId}/messages")).ReadAsync<List<MessageDto>>()).Single(m => m.Id == messageId);

    private static async Task DrainAsync(ServiceProvider worker)
    {
        var processor = worker.GetRequiredService<OutboxProcessor>();
        for (var i = 0; i < 50 && await processor.ProcessBatchAsync(default) > 0; i++)
        {
        }
    }

    [Fact]
    public async Task A_message_is_accepted_queued_then_delivered_by_the_worker()
    {
        var (client, claim) = await MyOpenClaimAsync("gb.adjuster1");
        var repairer = await AssignAnotherRepairerAsync(client, claim);
        Assert.Equal(repairer.Id, (await (await client.GetAsync($"/api/v1/claims/{claim.Id}")).ReadAsync<ClaimDetailDto>()).CurrentRepair!.RepairerId);

        var key = Guid.NewGuid().ToString();
        var sent = await SendAsync(client, claim.Id, key);
        Assert.Equal(HttpStatusCode.Accepted, sent.StatusCode);
        var message = await sent.ReadAsync<MessageDto>();
        Assert.Equal((MessageStatus.Queued, repairer.Name), (message.Status, message.Recipient));

        var replay = await SendAsync(client, claim.Id, key);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(message.Id, (await replay.ReadAsync<MessageDto>()).Id);

        await using (var worker = fixture.BuildWorkerServices())
        {
            await DrainAsync(worker);
        }

        var delivered = await MessageAsync(client, claim.Id, message.Id);
        Assert.Equal(MessageStatus.Delivered, delivered.Status);
        var attempt = Assert.Single(delivered.Attempts);
        Assert.Equal(DeliveryOutcome.Success, attempt.Outcome);
        Assert.StartsWith("stub-", attempt.ProviderMessageId, StringComparison.Ordinal);

        var timeline = await (await client.GetAsync($"/api/v1/claims/{claim.Id}/timeline?limit=4")).ReadAsync<TimelinePageDto>();
        var summaries = timeline.Items.Select(i => i.Summary).ToList();
        Assert.Equal(["Message delivered to repairer", "Message to repairer queued: Estimate please"], summaries.Take(2));
        Assert.Contains($"Repairer assigned: {repairer.Name}", summaries);
    }

    [Fact]
    public async Task A_message_that_keeps_failing_ends_failed_and_can_be_retried()
    {
        var (client, claim) = await MyOpenClaimAsync("gb.adjuster1", index: 1);
        await AssignAnotherRepairerAsync(client, claim);
        var message = await (await SendAsync(client, claim.Id, Guid.NewGuid().ToString(), "Will not arrive")).ReadAsync<MessageDto>();

        var failing = new Dictionary<string, string?> { ["Notifications:Stub:FailureRate"] = "1", ["Delivery:RetryBaseDelay"] = "00:00:00" };
        await using (var worker = fixture.BuildWorkerServices(failing))
        {
            await DrainAsync(worker);
        }

        var failed = await MessageAsync(client, claim.Id, message.Id);
        Assert.Equal(MessageStatus.Failed, failed.Status);
        Assert.Equal(DeliveryPolicy.MaxAttempts, failed.Attempts.Count);
        Assert.All(failed.Attempts, a => Assert.Equal(DeliveryOutcome.TransientFailure, a.Outcome));
        Assert.True(failed.CanRetry);

        var retried = await client.PostAsync($"/api/v1/messages/{message.Id}/retry", null);
        Assert.Equal(HttpStatusCode.Accepted, retried.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"/api/v1/messages/{message.Id}/retry", null)).StatusCode);

        await using (var worker = fixture.BuildWorkerServices())
        {
            await DrainAsync(worker);
        }
        var delivered = await MessageAsync(client, claim.Id, message.Id);
        Assert.Equal(MessageStatus.Delivered, delivered.Status);
        Assert.Equal(6, delivered.Attempts[^1].AttemptNo);
    }

    [Fact]
    public async Task Only_the_assigned_adjuster_messages_and_only_suitable_repairers_are_assigned()
    {
        var (client, claim) = await MyOpenClaimAsync("gb.adjuster1");
        var (colleague, _) = await fixture.SignInAsync("gb.adjuster2");
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(colleague, claim.Id, Guid.NewGuid().ToString())).StatusCode);

        var wrongKind = claim.LineOfBusiness == LineOfBusiness.Motor ? RepairerSpecialism.Property : RepairerSpecialism.Motor;
        var others = await (await client.GetAsync($"/api/v1/repairers?market={claim.MarketCode}")).ReadAsync<List<RepairerDto>>();
        var unsuitable = others.First(r => r.Specialism == wrongKind);
        var refused = await client.PostJsonAsync($"/api/v1/claims/{claim.Id}/repair-assignments", new AssignRepairerRequestDto(unsuitable.Id));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("repairer.wrong_specialism", await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        var (ieAdjuster, _) = await fixture.SignInAsync("ie.adjuster1");
        Assert.Equal(HttpStatusCode.NotFound, (await ieAdjuster.GetAsync($"/api/v1/claims/{claim.Id}/messages")).StatusCode);
    }
}
