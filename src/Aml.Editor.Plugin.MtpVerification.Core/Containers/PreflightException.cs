namespace Aml.Editor.Plugin.MtpVerification.Core.Containers;

public class PreflightException : Exception
{
    public PreflightException(string message) : base(message) { }
}
