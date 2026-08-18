namespace Aml.Editor.Plugin.MtpVerification.Core.Credentials;

/// <summary>An email/password pair held in an operating-system credential store.</summary>
/// <remarks>
/// Diverges from the MtpControl copy: that one's identity property is <c>UserName</c>, this one's
/// is <c>Email</c>. Deliberate — Semodia sign-in is by email address, PEA/OPC UA identity is by
/// username; the two plugins authenticate against genuinely different things.
/// </remarks>
public sealed record StoredCredential(string Email, string Password);
