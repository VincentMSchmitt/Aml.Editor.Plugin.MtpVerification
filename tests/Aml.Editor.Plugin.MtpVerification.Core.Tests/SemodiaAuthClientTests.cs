using System.Net;
using Aml.Editor.Plugin.MtpVerification.Core.Exceptions;
using Aml.Editor.Plugin.MtpVerification.Core.Services;
using RichardSzalay.MockHttp;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests;

public class SemodiaAuthClientTests
{
    private static HttpClient Client(MockHttpMessageHandler h)
    {
        var c = h.ToHttpClient();
        c.BaseAddress = new Uri("https://api.mtp.semodia.com/v1/");
        return c;
    }

    [Fact]
    public async Task LoginAsync_Success_ReturnsJwtFromBareStringBody()
    {
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Get, "https://api.mtp.semodia.com/v1/userManagement/user/token")
               .Respond("application/json", "{ \"emailConfirmed\": true, \"token\": \"eyJhbGciOiJIUzI1NiJ9.fake.token\" }");

        var sut = new SemodiaAuthClient(Client(handler));
        var jwt = await sut.LoginAsync("customer@example.com", "user-password", CancellationToken.None);

        Assert.Equal("eyJhbGciOiJIUzI1NiJ9.fake.token", jwt);
    }

    [Fact]
    public async Task LoginAsync_401_ThrowsAuthentication()
    {
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Get, "*userManagement/user/token").Respond(HttpStatusCode.Unauthorized);

        var sut = new SemodiaAuthClient(Client(handler));
        await Assert.ThrowsAsync<AuthenticationException>(
            () => sut.LoginAsync("bad@example.com", "wrong", CancellationToken.None));
    }

    [Fact]
    public async Task GetPlanNameAsync_Success_ReturnsName()
    {
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Get, "*billing/plan/name")
               .With(req => req.Headers.Authorization != null
                            && req.Headers.Authorization.Scheme == "Bearer"
                            && req.Headers.Authorization.Parameter == "test-jwt")
               .Respond("application/json", "{ \"name\": \"Personal Free\" }");

        var sut = new SemodiaAuthClient(Client(handler));
        var name = await sut.GetPlanNameAsync("test-jwt", CancellationToken.None);

        Assert.Equal("Personal Free", name);
    }

    [Fact]
    public async Task GetPlanNameAsync_401_ThrowsAuthentication()
    {
        var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Get, "*billing/plan/name").Respond(HttpStatusCode.Unauthorized);

        var sut = new SemodiaAuthClient(Client(handler));
        await Assert.ThrowsAsync<AuthenticationException>(
            () => sut.GetPlanNameAsync("expired", CancellationToken.None));
    }
}
