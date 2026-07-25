namespace Aml.Editor.Plugin.MtpVerification.Core.Models;

public sealed record MtpContext(
    string ContainerPath, string? ModuleName, string? MtpVersion, string? CaexVersion, int AspectCount);
