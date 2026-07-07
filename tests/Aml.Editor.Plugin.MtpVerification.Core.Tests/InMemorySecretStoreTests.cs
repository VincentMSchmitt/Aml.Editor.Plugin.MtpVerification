using Aml.Editor.Plugin.MtpVerification.Core.Tests.Fakes;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests;

public class InMemorySecretStoreTests
{
    [Fact]
    public void RoundTrips_And_Clears()
    {
        var store = new InMemorySecretStore();
        Assert.Null(store.GetApiKey());

        store.SetApiKey("secret-123");
        Assert.Equal("secret-123", store.GetApiKey());

        store.Clear();
        Assert.Null(store.GetApiKey());
    }
}
