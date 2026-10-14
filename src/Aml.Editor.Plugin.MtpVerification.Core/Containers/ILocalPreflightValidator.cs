namespace Aml.Editor.Plugin.MtpVerification.Core.Containers;

/// <summary>
/// Checks a container locally before any network call, so an obviously unfit file costs no
/// round trip and no validation token.
/// </summary>
public interface ILocalPreflightValidator
{
    /// <summary>Runs every local check and gathers the findings in one pass.</summary>
    /// <param name="containerPath">Full path to the MTP/AMLX container to inspect.</param>
    /// <returns>All findings; check <see cref="PreflightResult.HasBlockingErrors"/> before submitting.</returns>
    PreflightResult Validate(string containerPath);
}
