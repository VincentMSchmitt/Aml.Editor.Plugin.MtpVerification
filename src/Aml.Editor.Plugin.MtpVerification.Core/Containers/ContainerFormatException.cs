namespace Aml.Editor.Plugin.MtpVerification.Core.Containers;

/// <summary>
/// Thrown when a file that was supposed to be an MTP/AMLX container cannot be read as one —
/// it is not a valid ZIP, holds no <c>.aml</c> entry, or its AML does not parse. Distinct from
/// <see cref="PreflightException"/>, which reports a container that is readable but unfit to submit.
/// </summary>
public class ContainerFormatException : Exception
{
    /// <summary>Creates the exception with a message written to be shown to the user directly.</summary>
    /// <param name="message">What about the container could not be read.</param>
    public ContainerFormatException(string message) : base(message) { }
}
