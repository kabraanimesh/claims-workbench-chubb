using Claims.Api.Application.Common;
using Claims.Api.Application.Dtos.Documents;
using Claims.Api.Application.Services.Documents;
using Claims.Api.Domain.Events;
using Claims.Models.Entities;
using Claims.Models.Enums;
using Claims.UnitTests.Application.Fakes;

namespace Claims.UnitTests.Application;

public class DocumentServiceTests
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5, 6, 7, 8, 9];

    private readonly User _adjuster = TestData.Adjuster();
    private readonly Claim _claim;
    private readonly InMemoryDocuments _documents = new();
    private readonly FakeBlobStorage _storage = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeOutbox _outbox = new();

    public DocumentServiceTests() => _claim = TestData.Claim(_adjuster);

    private DocumentService Service(User? caller = null) => new(
        new InMemoryClaims(_claim), _documents, new NoQueries(), _storage, _unitOfWork, _outbox, FakeCaller.As(caller ?? _adjuster), new FakeClock());

    private Task<Result<UploadedDocumentDto>> Upload(byte[] bytes, string fileName = "front bumper.jpg", string? key = "key-1",
        DocumentCategory? category = DocumentCategory.Photo, User? caller = null) =>
        Service(caller).UploadAsync(_claim.Id, new DocumentUploadDto(category, fileName, bytes.Length, new MemoryStream(bytes)), key, default);

    [Fact]
    public async Task Stores_the_file_then_records_it_with_its_hash()
    {
        var result = await Upload(Jpeg, @"C:\Users\pat\Desktop\front bumper.JPG");

        var document = result.Value.Document;
        Assert.False(result.Value.Replayed);
        Assert.Equal("front bumper.JPG", document.FileName); // no client path
        Assert.Equal("image/jpeg", document.ContentType);    // the server's type, not the browser's
        Assert.True(document.CanPreview);
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Jpeg)), document.Sha256);
        var stored = Assert.Single(_documents.Items);
        Assert.Equal($"claims/{_claim.Id:N}/{stored.Id:N}", stored.StorageKey);
        Assert.Equal(Jpeg, _storage.Blobs[stored.StorageKey]);
        Assert.IsType<DocumentUploaded>(Assert.Single(_outbox.Events));
        Assert.Equal("DocumentUploaded", Assert.Single(_unitOfWork.Saves)!.Action);
    }

    [Fact]
    public async Task The_same_idempotency_key_returns_the_first_upload()
    {
        var first = await Upload(Jpeg);
        var again = await Upload(Jpeg);

        Assert.True(again.Value.Replayed);
        Assert.Equal(first.Value.Document.Id, again.Value.Document.Id);
        Assert.Single(_documents.Items);
        Assert.Single(_storage.Blobs);
    }

    [Fact]
    public async Task Keys_belong_to_the_user_who_sent_them()
    {
        var colleague = TestData.Adjuster();
        _claim.AssignedAdjusterId = colleague.Id;
        _claim.AssignedAdjuster = colleague;
        await Upload(Jpeg, caller: colleague);
        _claim.AssignedAdjusterId = _adjuster.Id;
        _claim.AssignedAdjuster = _adjuster;

        var mine = await Upload(Jpeg); // same key, different user: a new upload, not theirs

        Assert.False(mine.Value.Replayed);
        Assert.Equal(2, _documents.Items.Count);
    }

    [Fact]
    public async Task An_idempotency_key_is_required()
    {
        var result = await Upload(Jpeg, key: " ");

        Assert.Contains("Idempotency-Key", result.Error!.Fields!.Keys);
        Assert.Empty(_storage.Blobs);
    }

    [Theory]
    [InlineData("setup.exe", "document.type_not_allowed")]
    [InlineData("photo.png", "document.content_mismatch")] // JPEG bytes with a .png name
    [InlineData("", "document.name_missing")]
    public async Task Refuses_files_that_are_not_on_the_allow_list(string fileName, string code)
    {
        var result = await Upload(Jpeg, fileName);

        Assert.Equal(code, result.Error!.Code);
        Assert.Contains("file", result.Error.Fields!.Keys);
        Assert.Empty(_storage.Blobs);
    }

    [Fact]
    public async Task Refuses_empty_files_and_needs_a_category()
    {
        Assert.Equal("document.empty", (await Upload([], "empty.txt")).Error!.Code);
        Assert.Contains("category", (await Upload(Jpeg, key: "k2", category: null)).Error!.Fields!.Keys);
    }

    [Fact]
    public async Task Only_the_assigned_adjuster_uploads()
    {
        var result = await Upload(Jpeg, caller: TestData.Adjuster());

        Assert.Equal(ErrorType.Forbidden, result.Error!.Type);
    }

    [Fact]
    public async Task Removes_the_blob_when_the_record_cannot_be_saved()
    {
        _unitOfWork.FailWithConcurrencyConflict = true;

        await Assert.ThrowsAnyAsync<Exception>(() => Upload(Jpeg));

        var key = Assert.Single(_storage.Deleted);
        Assert.DoesNotContain(key, _storage.Blobs.Keys);
    }

    [Fact]
    public async Task Links_open_previewable_files_in_place_and_download_the_rest()
    {
        var photo = (await Upload(Jpeg)).Value.Document;
        var notes = (await Upload("call notes"u8.ToArray(), "notes.txt", key: "key-2", category: DocumentCategory.Correspondence)).Value.Document;

        var photoLink = await Service().GetLinkAsync(photo.Id, inline: true, default);
        await Service().GetLinkAsync(notes.Id, inline: true, default);

        Assert.True(photoLink.IsSuccess);
        Assert.Equal([true, false], _storage.Links.Select(l => l.Inline));
    }

    [Fact]
    public async Task Quarantined_and_other_markets_documents_cannot_be_fetched()
    {
        var photo = (await Upload(Jpeg)).Value.Document;
        var elsewhere = TestData.Adjuster(market: "FR");
        Assert.Equal(ErrorType.NotFound, (await Service(elsewhere).GetLinkAsync(photo.Id, false, default)).Error!.Type);

        _documents.Items[0].Status = DocumentStatus.Quarantined;
        Assert.Equal("document.quarantined", (await Service().GetLinkAsync(photo.Id, false, default)).Error!.Code);
    }
}
