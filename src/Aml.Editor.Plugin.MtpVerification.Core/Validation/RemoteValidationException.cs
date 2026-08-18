namespace Aml.Editor.Plugin.MtpVerification.Core.Validation;

public class RemoteValidationException : Exception
{
    public RemoteValidationException(string message) : base(message) { }
}
