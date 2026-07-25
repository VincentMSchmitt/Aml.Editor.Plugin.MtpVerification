using Aml.Editor.Plugin.MtpVerification.Core.Models;
using Aml.Editor.Plugin.MtpVerification.Core.Tests.Fakes;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests;

public class InMemoryCredentialStoreTests
{
    [Fact]
    public void RoundTrips_And_Clears()
    {
        var store = new InMemoryCredentialStore();
        Assert.Null(store.GetCredentials());

        store.SetCredentials(new Credentials("user@example.com", "secret-123"));
        var creds = store.GetCredentials();
        Assert.NotNull(creds);
        Assert.Equal("user@example.com", creds!.Email);
        Assert.Equal("secret-123", creds.Password);

        store.Clear();
        Assert.Null(store.GetCredentials());
    }
}
