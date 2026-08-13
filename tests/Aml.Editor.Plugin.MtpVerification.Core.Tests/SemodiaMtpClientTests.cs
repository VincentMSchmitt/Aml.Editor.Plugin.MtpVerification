using System.Net;
using System.Text;
using Aml.Editor.Plugin.MtpVerification.Core.Exceptions;
using Aml.Editor.Plugin.MtpVerification.Core.Services;
using RichardSzalay.MockHttp;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests;

public class SemodiaMtpClientTests
{
    private static HttpClient Client(MockHttpMessageHandler h)
    {
        var c = h.ToHttpClient();
        c.BaseAddress = new Uri("https://api.mtp.semodia.com/v1/");
        return c;
    }

    private static MemoryStream FakeContainer() => new(Encoding.ASCII.GetBytes("PKfake"));

    [Fact]
    public async Task ValidateAsync_Success_ReturnsReportIdAndSendsBearerAndField()
    {
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Post, "https://api.mtp.semodia.com/v1/MtpValidator/validate")
               .With(req => req.Headers.Authorization != null
                            && req.Headers.Authorization.Scheme == "Bearer"
                            && req.Headers.Authorization.Parameter == "test-jwt"
                            && req.Content is MultipartFormDataContent mp
                            && mp.Any(p => p.Headers.ContentDisposition?.Name?.Trim('"') == "mtpUpload"))
               .Respond("application/json", "{ \"reportID\": \"11111111-2222-3333-4444-555555555555\" }");

        var sut = new SemodiaMtpClient(Client(handler));
        var reportId = await sut.ValidateAsync(FakeContainer(), "m.mtp", "test-jwt", CancellationToken.None);

        Assert.Equal("11111111-2222-3333-4444-555555555555", reportId);
    }

    [Theory]
    [InlineData("m.mtp", "application/mtp")]
    [InlineData("m.amlx", "application/mtp")]
    [InlineData("direct.aml", "application/xml")]
    [InlineData("Direct.AML", "application/xml")]
    public async Task ValidateAsync_PicksContentTypeFromExtension(string fileName, string expectedContentType)
    {
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Post, "https://api.mtp.semodia.com/v1/MtpValidator/validate")
               .With(req => req.Content is MultipartFormDataContent mp
                            && mp.Any(p => p.Headers.ContentType?.MediaType == expectedContentType))
               .Respond("application/json", "{ \"reportID\": \"11111111-2222-3333-4444-555555555555\" }");

        var sut = new SemodiaMtpClient(Client(handler));
        var reportId = await sut.ValidateAsync(FakeContainer(), fileName, "test-jwt", CancellationToken.None);

        Assert.Equal("11111111-2222-3333-4444-555555555555", reportId);
    }

    [Fact]
    public async Task ValidateAsync_StripsLeadingUtf8BomFromBareAmlUploads()
    {
        // Regression test (live-API evidence): a UTF-8-BOM-prefixed .aml — a very common export
        // artifact — was rejected by the validator with "does not have a valid XML declaration
        // or CAEXFile root element" even though the content itself was well-formed.
        // Bytes must be captured synchronously inside the predicate — form/content are disposed
        // by the time ValidateAsync returns.
        byte[]? sentBytes = null;
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Post, "https://api.mtp.semodia.com/v1/MtpValidator/validate")
               .With(req =>
               {
                   if (req.Content is MultipartFormDataContent mp)
                   {
                       var part = mp.FirstOrDefault(p => p.Headers.ContentDisposition?.Name?.Trim('"') == "mtpUpload");
                       sentBytes = part?.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                   }
                   return true;
               })
               .Respond("application/json", "{ \"reportID\": \"11111111-2222-3333-4444-555555555555\" }");

        var xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<CAEXFile></CAEXFile>";
        var bomPrefixed = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes(xml)).ToArray();

        var sut = new SemodiaMtpClient(Client(handler));
        await sut.ValidateAsync(new MemoryStream(bomPrefixed), "direct.aml", "test-jwt", CancellationToken.None);

        Assert.Equal(Encoding.UTF8.GetBytes(xml), sentBytes);
    }

    [Fact]
    public async Task ValidateAsync_LeavesMtpContainerBytesUntouched()
    {
        byte[]? sentBytes = null;
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Post, "https://api.mtp.semodia.com/v1/MtpValidator/validate")
               .With(req =>
               {
                   if (req.Content is MultipartFormDataContent mp)
                   {
                       var part = mp.FirstOrDefault(p => p.Headers.ContentDisposition?.Name?.Trim('"') == "mtpUpload");
                       sentBytes = part?.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                   }
                   return true;
               })
               .Respond("application/json", "{ \"reportID\": \"11111111-2222-3333-4444-555555555555\" }");

        var zipBytes = Encoding.ASCII.GetBytes("PKfakezipcontent");

        var sut = new SemodiaMtpClient(Client(handler));
        await sut.ValidateAsync(new MemoryStream(zipBytes), "m.mtp", "test-jwt", CancellationToken.None);

        Assert.Equal(zipBytes, sentBytes);
    }

    [Fact]
    public async Task ValidateAsync_401_ThrowsAuthentication()
    {
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Post, "*MtpValidator/validate").Respond(HttpStatusCode.Unauthorized);
        var sut = new SemodiaMtpClient(Client(handler));
        await Assert.ThrowsAsync<AuthenticationException>(
            () => sut.ValidateAsync(FakeContainer(), "m.mtp", "bad-jwt", CancellationToken.None));
    }

    [Fact]
    public async Task ValidateAsync_402_ThrowsValidationToken()
    {
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Post, "*MtpValidator/validate").Respond((HttpStatusCode)402);
        var sut = new SemodiaMtpClient(Client(handler));
        await Assert.ThrowsAsync<ValidationTokenException>(
            () => sut.ValidateAsync(FakeContainer(), "m.mtp", "jwt", CancellationToken.None));
    }

    [Fact]
    public async Task ValidateAsync_500_ThrowsRemoteValidation()
    {
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Post, "*MtpValidator/validate").Respond(HttpStatusCode.InternalServerError);
        var sut = new SemodiaMtpClient(Client(handler));
        await Assert.ThrowsAsync<RemoteValidationException>(
            () => sut.ValidateAsync(FakeContainer(), "m.mtp", "jwt", CancellationToken.None));
    }

    [Fact]
    public async Task ExportReportAsync_Success_ReturnsPdfBytes()
    {
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Get, "*MtpValidator/report/r1/export*")
               .With(req => req.Headers.Authorization != null && req.Headers.Authorization.Parameter == "test-jwt")
               .Respond("application/pdf", new MemoryStream(Encoding.ASCII.GetBytes("%PDF-fake")));

        var sut = new SemodiaMtpClient(Client(handler));
        var bytes = await sut.ExportReportAsync("r1", "test-jwt", CancellationToken.None);

        Assert.Equal("%PDF-fake", Encoding.ASCII.GetString(bytes));
    }

    [Fact]
    public async Task ExportReportAsync_404_ThrowsReportNotReady()
    {
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Get, "*MtpValidator/report/r1/export*").Respond(HttpStatusCode.NotFound);
        var sut = new SemodiaMtpClient(Client(handler));
        var ex = await Assert.ThrowsAsync<ReportNotReadyException>(
            () => sut.ExportReportAsync("r1", "jwt", CancellationToken.None));
        Assert.Equal("r1", ex.ReportId);
    }

    [Fact]
    public async Task ExportReportAsync_401_ThrowsAuthentication()
    {
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Get, "*MtpValidator/report/r1/export*").Respond(HttpStatusCode.Unauthorized);
        var sut = new SemodiaMtpClient(Client(handler));
        await Assert.ThrowsAsync<AuthenticationException>(
            () => sut.ExportReportAsync("r1", "jwt", CancellationToken.None));
    }
}
