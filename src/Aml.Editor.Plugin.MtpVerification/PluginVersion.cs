using System.Reflection;

namespace Aml.Editor.Plugin.MtpVerification;

/// <summary>
/// The version shown in the About/Onboarding windows, read from the assembly at runtime so it
/// always matches the csproj's &lt;Version&gt; instead of being duplicated as XAML literals.
/// Reads InformationalVersion (not AssemblyVersion) because that's the one that carries the
/// csproj's Version string verbatim; a "+&lt;git sha&gt;" build-metadata suffix is trimmed off
/// since the SDK appends one automatically when the repo has a git HEAD.
/// </summary>
internal static class PluginVersion
{
    internal static readonly string Current = ReadCurrent();

    private static string ReadCurrent()
    {
        var informational = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrEmpty(informational)) return "0.0.0";

        var plusIndex = informational.IndexOf('+');
        return plusIndex >= 0 ? informational[..plusIndex] : informational;
    }
}
