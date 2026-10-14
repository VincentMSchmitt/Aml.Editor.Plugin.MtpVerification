namespace Aml.Editor.Plugin.MtpVerification.Core.Validation;

/// <summary>
/// Thrown when the Semodia MTP Platform rejects or fails a validation request — a non-success
/// status, or a response whose body does not carry the report id the caller needs.
/// </summary>
public class RemoteValidationException : Exception
{
    /// <summary>Creates the exception with a message written to be shown to the user directly.</summary>
    /// <param name="message">What the remote service reported.</param>
    public RemoteValidationException(string message) : base(message) { }
}
