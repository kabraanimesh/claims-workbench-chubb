using System.Text;
using Claims.Api.Domain;
using Claims.Api.Domain.Rules;

namespace Claims.UnitTests.Domain;

public class DocumentRulesTests
{
    private static (AcceptedFile? File, DomainError? Error) Check(string name, byte[] header, long length = 1_000) =>
        DocumentRules.Check(name, length, header);

    [Theory]
    [InlineData("estimate.pdf", "%PDF-1.7", "application/pdf")]
    [InlineData("photo.webp", "RIFF\0\0\0\0WEBPVP8 ", "image/webp")]
    [InlineData("report.DOCX", "PK\u0003\u0004rest", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData("call.txt", "Spoke to Pat", "text/plain")]
    public void Accepts_files_whose_contents_match_their_extension(string name, string header, string contentType)
    {
        var (file, error) = Check(name, Encoding.Latin1.GetBytes(header));

        Assert.Null(error);
        Assert.Equal(contentType, file!.ContentType);
    }

    [Fact]
    public void Refuses_binary_content_named_as_text_and_oversized_files()
    {
        Assert.Equal("document.content_mismatch", Check("notes.txt", [0x4D, 0x5A, 0x00, 0x90]).Error!.Code);
        Assert.Equal("document.too_large", Check("big.pdf", "%PDF-"u8.ToArray(), DocumentRules.MaxBytes + 1).Error!.Code);
        Assert.Null(Check("max.pdf", "%PDF-"u8.ToArray(), DocumentRules.MaxBytes).Error);
    }

    [Fact]
    public void Cleans_names_but_keeps_the_extension()
    {
        Assert.Equal("evil.pdf", DocumentRules.CleanFileName("../../etc/evil.pdf"));
        Assert.Equal("quote.pdf", DocumentRules.CleanFileName("quo\"te\u0007.pdf"));
        var longName = DocumentRules.CleanFileName(new string('a', 300) + ".jpeg");
        Assert.Equal(DocumentRules.MaxFileNameLength, longName.Length);
        Assert.EndsWith(".jpeg", longName, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_images_and_pdfs_preview_in_the_browser()
    {
        Assert.True(DocumentRules.CanPreview("image/png"));
        Assert.True(DocumentRules.CanPreview("application/pdf"));
        Assert.False(DocumentRules.CanPreview("text/plain")); // could carry HTML-looking content; always download
    }
}
