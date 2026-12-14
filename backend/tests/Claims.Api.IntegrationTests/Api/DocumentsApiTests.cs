using System.Net;
using System.Net.Http.Headers;
using Claims.Api.Application.Dtos.Claims;
using Claims.Api.Application.Dtos.Documents;
using Claims.Api.IntegrationTests.Infrastructure;
using Claims.Models.Enums;

namespace Claims.Api.IntegrationTests.Api;

[Collection(PostgresDatabase.Name)]
public class DocumentsApiTests(PostgresFixture fixture)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 1, 2, 3, 4];

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, Guid claimId, byte[] bytes, string fileName, string? key,
        string category = "Photo")
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream"); // what the browser claims is ignored
        form.Add(file, "file", fileName);
        form.Add(new StringContent(category), "category");
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/claims/{claimId}/documents") { Content = form };
        if (key is not null) request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request);
    }

    private async Task<(HttpClient Client, Guid ClaimId)> MyClaimAsync(string username)
    {
        var (client, _) = await fixture.SignInAsync(username);
        var page = await (await client.GetAsync("/api/v1/claims?view=MyActions&pageSize=5")).ReadAsync<CaseloadPageDto>();
        return (client, page.Items[0].Id);
    }

    [Fact]
    public async Task An_adjuster_uploads_a_photo_sees_it_listed_and_downloads_it()
    {
        var (client, claimId) = await MyClaimAsync("ie.adjuster2");
        var key = Guid.NewGuid().ToString();

        var created = await UploadAsync(client, claimId, Png, "rear door.png", key);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var document = await created.ReadAsync<DocumentDto>();
        Assert.Equal("image/png", document.ContentType);
        Assert.Equal(DocumentCategory.Photo, document.Category);

        var replay = await UploadAsync(client, claimId, Png, "rear door.png", key);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(document.Id, (await replay.ReadAsync<DocumentDto>()).Id);

        var listed = await (await client.GetAsync($"/api/v1/claims/{claimId}/documents?category=Photo")).ReadAsync<List<DocumentDto>>();
        Assert.Equal(document.Id, listed[0].Id);
        Assert.Single(listed, d => d.Id == document.Id);
        Assert.Empty(await (await client.GetAsync($"/api/v1/claims/{claimId}/documents?category=Invoice")).ReadAsync<List<DocumentDto>>());

        var link = await (await client.GetAsync($"/api/v1/documents/{document.Id}/link?inline=true")).ReadAsync<DocumentLinkDto>();
        using var storage = new HttpClient();
        var download = await storage.GetAsync(link.Url);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(Png, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal("image/png", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("rear door.png", download.Content.Headers.ContentDisposition?.FileNameStar);

        var timeline = await (await client.GetAsync($"/api/v1/claims/{claimId}/timeline?limit=1")).ReadAsync<TimelinePageDto>();
        Assert.Equal("Document uploaded: rear door.png", timeline.Items[0].Summary);
    }

    [Fact]
    public async Task Uploads_need_a_key_an_allowed_type_and_the_assigned_adjuster()
    {
        var (client, claimId) = await MyClaimAsync("ie.adjuster2");

        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(client, claimId, Png, "door.png", key: null)).StatusCode);
        var renamed = await UploadAsync(client, claimId, [0x4D, 0x5A, 0x90, 0x00], "invoice.pdf", Guid.NewGuid().ToString(), "Invoice");
        Assert.Equal(HttpStatusCode.BadRequest, renamed.StatusCode);
        Assert.Contains("document.content_mismatch", await renamed.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        var (colleague, _) = await fixture.SignInAsync("ie.adjuster1");
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(colleague, claimId, Png, "door.png", Guid.NewGuid().ToString())).StatusCode);
        var (otherMarket, _) = await fixture.SignInAsync("gb.adjuster1");
        Assert.Equal(HttpStatusCode.NotFound, (await otherMarket.GetAsync($"/api/v1/claims/{claimId}/documents")).StatusCode);
    }
}
