using System;
using System.Runtime.InteropServices;
using System.Text;
using Aml.Editor.Plugin.MtpVerification.Core.Credentials;

namespace Aml.Editor.Plugin.MtpVerification.Credentials;

/// <summary>
/// Stores one credential as a CRED_TYPE_GENERIC entry in the Windows Credential Manager,
/// visible to the user under Control Panel → Credential Manager. Windows-only by
/// construction, which is why it lives outside Core.
/// </summary>
public sealed class WindowsCredentialManagerStore : ICredentialStore
{
    private const string TargetName = "Aml.Editor.Plugin.MtpVerification";
    private const int CRED_TYPE_GENERIC = 1;
    private const int CRED_PERSIST_LOCAL_MACHINE = 2;
    private const int ERROR_NOT_FOUND = 1168;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CREDENTIAL
    {
        public int Flags;
        public int Type;
        public string TargetName;
        public string? Comment;
        public long LastWritten;
        public int CredentialBlobSize;
        public IntPtr CredentialBlob;
        public int Persist;
        public int AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string? UserName;
    }

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CredWriteW(ref CREDENTIAL credential, int flags);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CredReadW(string target, int type, int reservedFlag, out IntPtr credentialPtr);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CredDeleteW(string target, int type, int reservedFlag);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern void CredFree(IntPtr buffer);

    /// <inheritdoc />
    public StoredCredential? Get()
    {
        if (!CredReadW(TargetName, CRED_TYPE_GENERIC, 0, out var credentialPtr))
        {
            return null; // includes ERROR_NOT_FOUND — no stored login is not an error case here
        }

        try
        {
            var credential = Marshal.PtrToStructure<CREDENTIAL>(credentialPtr);
            var password = credential.CredentialBlobSize > 0 && credential.CredentialBlob != IntPtr.Zero
                ? Encoding.Unicode.GetString(MarshalBlob(credential.CredentialBlob, credential.CredentialBlobSize))
                : string.Empty;
            var email = credential.UserName ?? string.Empty;
            return new StoredCredential(email, password);
        }
        catch
        {
            return null;
        }
        finally
        {
            CredFree(credentialPtr);
        }
    }

    /// <inheritdoc />
    public void Set(StoredCredential credential)
    {
        var passwordBytes = Encoding.Unicode.GetBytes(credential.Password);
        var blobPtr = Marshal.AllocHGlobal(passwordBytes.Length);
        try
        {
            Marshal.Copy(passwordBytes, 0, blobPtr, passwordBytes.Length);

            var native = new CREDENTIAL
            {
                Flags = 0,
                Type = CRED_TYPE_GENERIC,
                TargetName = TargetName,
                Comment = null,
                LastWritten = 0,
                CredentialBlobSize = passwordBytes.Length,
                CredentialBlob = blobPtr,
                Persist = CRED_PERSIST_LOCAL_MACHINE,
                AttributeCount = 0,
                Attributes = IntPtr.Zero,
                TargetAlias = null,
                UserName = credential.Email
            };

            if (!CredWriteW(ref native, 0))
            {
                throw new InvalidOperationException(
                    $"Failed to write Windows credential (Win32 error {Marshal.GetLastWin32Error()}).");
            }
        }
        finally
        {
            Marshal.FreeHGlobal(blobPtr);
        }
    }

    /// <inheritdoc />
    public void Clear()
    {
        if (!CredDeleteW(TargetName, CRED_TYPE_GENERIC, 0))
        {
            var error = Marshal.GetLastWin32Error();
            if (error != ERROR_NOT_FOUND)
            {
                throw new InvalidOperationException(
                    $"Failed to delete Windows credential (Win32 error {error}).");
            }
        }
    }

    private static byte[] MarshalBlob(IntPtr blobPtr, int size)
    {
        var bytes = new byte[size];
        Marshal.Copy(blobPtr, bytes, 0, size);
        return bytes;
    }
}
