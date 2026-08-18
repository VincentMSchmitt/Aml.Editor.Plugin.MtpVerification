namespace Aml.Editor.Plugin.MtpVerification.Core.Containers;

public interface ILocalPreflightValidator
{
    PreflightResult Validate(string containerPath);
}
