using Aml.Editor.Plugin.MtpVerification.Core.Models;
using Aml.Editor.Plugin.MtpVerification.Core.Services;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests;

public class JsonPluginSettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mtp-settings-" + Guid.NewGuid());

    private string FilePath => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void Load_returns_defaults_when_the_file_is_absent()
    {
        var settings = new JsonPluginSettingsStore(FilePath).Load();

        Assert.False(settings.DontShowOnboardingAgain);
        Assert.True(settings.OpenAmlInEditor);
        Assert.True(settings.OpenPdfAfterSave);
    }

    [Fact]
    public void Save_then_Load_round_trips_every_field()
    {
        var store = new JsonPluginSettingsStore(FilePath);
        store.Save(new PluginSettings
        {
            DontShowOnboardingAgain = true,
            OpenAmlInEditor = false,
            OpenPdfAfterSave = false
        });

        var reloaded = store.Load();

        Assert.True(reloaded.DontShowOnboardingAgain);
        Assert.False(reloaded.OpenAmlInEditor);
        Assert.False(reloaded.OpenPdfAfterSave);
    }

    [Fact]
    public void Save_creates_the_directory_when_it_does_not_exist()
    {
        new JsonPluginSettingsStore(FilePath).Save(new PluginSettings());

        Assert.True(File.Exists(FilePath));
    }

    [Fact]
    public void Load_returns_defaults_when_the_file_is_malformed()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "{ this is not json");

        var settings = new JsonPluginSettingsStore(FilePath).Load();

        Assert.False(settings.DontShowOnboardingAgain);
        Assert.True(settings.OpenAmlInEditor);
    }

    [Fact]
    public void Load_returns_defaults_when_the_file_holds_a_json_null()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "null");

        var settings = new JsonPluginSettingsStore(FilePath).Load();

        Assert.True(settings.OpenPdfAfterSave);
    }
}
