namespace Aml.Editor.Plugin.MtpVerification.Core.Credentials;

/// <summary>
/// The result of a sign-in or sign-out attempt. <see cref="Message"/> is the exact wording
/// the settings dialog shows, so the dialog never has to invent its own.
/// </summary>
public sealed record CredentialOutcome(bool Success, string Message);
