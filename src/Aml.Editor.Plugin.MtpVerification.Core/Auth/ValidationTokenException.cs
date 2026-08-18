namespace Aml.Editor.Plugin.MtpVerification.Core.Auth;

public class ValidationTokenException : Exception
{
    public ValidationTokenException(string message) : base(message) { }
}
