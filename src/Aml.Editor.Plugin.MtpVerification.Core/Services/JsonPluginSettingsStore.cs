using System.Text.Json;
using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

/// <summary>
/// Stores the plugin's settings as JSON next to the user's other roaming application data.
/// Reading is deliberately total: a corrupt or half-written file must never stop the plugin
/// from activating, so every read failure falls back to defaults.
/// </summary>
public sealed class JsonPluginSettingsStore : IPluginSettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private readonly string _filePath;

    public JsonPluginSettingsStore(string? filePath = null) => _filePath = filePath ?? DefaultPath();

    public static string DefaultPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Aml.Editor.Plugin.MtpVerification",
        "settings.json");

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

    public void Save(PluginSettings settings)
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        File.WriteAllText(_filePath, JsonSerializer.Serialize(settings, Options));
    }
}
