namespace Aml.Editor.Plugin.MtpVerification.Core.Containers;

/// <summary>Summary metadata read from an MTP container, for display in a plugin's context line.</summary>
public sealed record MtpContext(
    string ContainerPath, string? ModuleName, string? MtpVersion, string? CaexVersion, int AspectCount);
