namespace Aml.Editor.Plugin.MtpVerification.Core.Models;

public sealed record ValidationSummary(
    int Information, int Recommendation, int Warning, int Error, int Critical)
{
    public int Total => Information + Recommendation + Warning + Error + Critical;
}
