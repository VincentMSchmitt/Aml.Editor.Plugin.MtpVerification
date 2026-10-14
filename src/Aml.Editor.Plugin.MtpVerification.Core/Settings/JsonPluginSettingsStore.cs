using System.Text.Json;

namespace Aml.Editor.Plugin.MtpVerification.Core.Settings;

/// <summary>
/// Stores the plugin's settings as JSON next to the user's other roaming application data.
/// Reading is deliberately total: a corrupt or half-written file must never stop the plugin
/// from activating, so every read failure falls back to defaults.
/// </summary>
public sealed class JsonPluginSettingsStore : IPluginSettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private readonly string _filePath;

    /// <summary>Creates a store over a settings file.</summary>
    /// <param name="filePath">
    /// Where to keep the file. Defaults to <see cref="DefaultPath"/>; tests pass a temp path.
    /// </param>
    public JsonPluginSettingsStore(string? filePath = null) => _filePath = filePath ?? DefaultPath();

    /// <summary>The per-user settings path under roaming application data.</summary>
    /// <returns>Full path of <c>settings.json</c> in this plugin's own folder.</returns>
    public static string DefaultPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Aml.Editor.Plugin.MtpVerification",
        "settings.json");

    /// <inheritdoc />
    public PluginSettings Load()
    {
        try
        {
            if (!File.Exists(_filePath)) return new PluginSettings();
            return JsonSerializer.Deserialize<PluginSettings>(File.ReadAllText(_filePath), Options)
                   ?? new PluginSettings();
        }
        catch (Exception)
        {
            return new PluginSettings();
        }
    }

    /// <inheritdoc />
    public void Save(PluginSettings settings)
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        File.WriteAllText(_filePath, JsonSerializer.Serialize(settings, Options));
    }
}
