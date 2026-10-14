namespace Aml.Editor.Plugin.MtpVerification.Core.Containers;

/// <summary>
/// Thrown when local preflight finds a blocking problem, so the container is never submitted.
/// Preflight runs before any network call, which is why this failure costs no round trip.
/// </summary>
public class PreflightException : Exception
{
    /// <summary>Creates the exception with a message written to be shown to the user directly.</summary>
    /// <param name="message">The blocking diagnostic, already worded for display.</param>
    public PreflightException(string message) : base(message) { }
}
