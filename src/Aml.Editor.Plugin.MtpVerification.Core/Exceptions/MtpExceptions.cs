namespace Aml.Editor.Plugin.MtpVerification.Core.Exceptions;

public class ContainerFormatException : Exception
{
    public ContainerFormatException(string message) : base(message) { }
}

public class PreflightException : Exception
{
    public PreflightException(string message) : base(message) { }
}

public class AuthenticationException : Exception
{
    public AuthenticationException(string message) : base(message) { }
}

public class ValidationTokenException : Exception
{
    public ValidationTokenException(string message) : base(message) { }
}

public class RemoteValidationException : Exception
{
    public RemoteValidationException(string message) : base(message) { }
}
