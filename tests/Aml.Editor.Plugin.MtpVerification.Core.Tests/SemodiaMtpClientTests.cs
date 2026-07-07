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
        c.BaseAddress = new Uri("https://api.mtp.semodia.com/v2/");
        return c;
    }

    private static MemoryStream FakeContainer() => new(Encoding.ASCII.GetBytes("PKfake"));

    [Fact]
    public async Task ValidateAsync_Success_DeserializesReportAndSendsKeyAndField()
    {
        var json = File.ReadAllText("Fixtures/validation_response.json");
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Post, "https://api.mtp.semodia.com/v2/MtpValidator/validate")
               .With(req => req.Headers.Contains("x-api-key")
                            && req.Content is MultipartFormDataContent mp
                            && mp.Any(p => p.Headers.ContentDisposition?.Name?.Trim('"') == "mtpUpload"))
               .Respond("application/json", json);

        var sut = new SemodiaMtpClient(Client(handler));
        var result = await sut.ValidateAsync(FakeContainer(), "m.mtp", "test-key", CancellationToken.None);

        Assert.Equal("11111111-2222-3333-4444-555555555555", result.ReportId);
        Assert.Equal(2, result.DetectedViolations!.Count);
        Assert.Equal("MTP-001", result.DetectedViolations![0].RuleId);
    }

    [Fact]
    public async Task ValidateAsync_401_ThrowsAuthentication()
    {
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Post, "*MtpValidator/validate").Respond(HttpStatusCode.Unauthorized);
        var sut = new SemodiaMtpClient(Client(handler));
        await Assert.ThrowsAsync<AuthenticationException>(
            () => sut.ValidateAsync(FakeContainer(), "m.mtp", "bad", CancellationToken.None));
    }

    [Fact]
    public async Task ValidateAsync_402_ThrowsValidationToken()
    {
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Post, "*MtpValidator/validate").Respond((HttpStatusCode)402);
        var sut = new SemodiaMtpClient(Client(handler));
        await Assert.ThrowsAsync<ValidationTokenException>(
            () => sut.ValidateAsync(FakeContainer(), "m.mtp", "k", CancellationToken.None));
    }

    [Fact]
    public async Task ValidateAsync_500_ThrowsRemoteValidation()
    {
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Post, "*MtpValidator/validate").Respond(HttpStatusCode.InternalServerError);
        var sut = new SemodiaMtpClient(Client(handler));
        await Assert.ThrowsAsync<RemoteValidationException>(
            () => sut.ValidateAsync(FakeContainer(), "m.mtp", "k", CancellationToken.None));
    }

    [Fact]
    public async Task VerifyKeyAsync_200_ReturnsTrue_401_ReturnsFalse()
    {
        var ok = new MockHttpMessageHandler();
        ok.When(HttpMethod.Get, "*Ping/key").Respond(HttpStatusCode.OK);
        Assert.True(await new SemodiaMtpClient(Client(ok)).VerifyKeyAsync("k", CancellationToken.None));

        var bad = new MockHttpMessageHandler();
        bad.When(HttpMethod.Get, "*Ping/key").Respond(HttpStatusCode.Unauthorized);
        Assert.False(await new SemodiaMtpClient(Client(bad)).VerifyKeyAsync("k", CancellationToken.None));
    }
}
