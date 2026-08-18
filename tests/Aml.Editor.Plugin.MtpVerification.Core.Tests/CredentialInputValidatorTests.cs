using Aml.Editor.Plugin.MtpVerification.Core.Credentials;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests;

public class CredentialInputValidatorTests
{
    [Theory]
    // password missing
    [InlineData("a@b.co.uk", null, false)]
    [InlineData("a@b.co.uk", "", false)]
    [InlineData("a@b.co.uk", "   ", false)]
    // email missing
    [InlineData(null, "pw", false)]
    [InlineData("", "pw", false)]
    [InlineData("   ", "pw", false)]
    // email malformed
    [InlineData("vincent", "pw", false)]
    [InlineData("@icloud.com", "pw", false)]
    [InlineData("vincent@", "pw", false)]
    // usable
    [InlineData("vincent@icloud", "pw", true)]
    [InlineData("a@b.co.uk", "pw", true)]
    public void IsUsable_MatchesTheApprovedTable(string? email, string? password, bool expected)
    {
        Assert.Equal(expected, CredentialInputValidator.IsUsable(email, password));
    }

    [Fact]
    public void IsUsable_ToleratesSurroundingWhitespace()
    {
        Assert.True(CredentialInputValidator.IsUsable("  a@b.co.uk  ", "pw"));
    }
}
