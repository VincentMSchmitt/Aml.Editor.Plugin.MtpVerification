using System.IO.Compression;
using Aml.Editor.Plugin.MtpVerification.Core.Services;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests;

public class LocalPreflightValidatorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mtp-pf-" + Guid.NewGuid());
    public LocalPreflightValidatorTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private string Zip(bool withAml)
    {
        var path = Path.Combine(_dir, "c.mtp");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        if (withAml) zip.CreateEntry("root.aml");
        else zip.CreateEntry("readme.txt");
        return path;
    }

    [Fact]
    public void Validate_MissingFile_Blocking()
    {
        var r = new LocalPreflightValidator().Validate(Path.Combine(_dir, "nope.mtp"));
        Assert.True(r.HasBlockingErrors);
        Assert.Contains(r.Diagnostics, d => d.Code == "LOCAL_FILE_NOT_FOUND");
    }

    [Fact]
    public void Validate_EmptyFile_Blocking()
    {
        var p = Path.Combine(_dir, "empty.mtp");
        File.WriteAllBytes(p, Array.Empty<byte>());
        var r = new LocalPreflightValidator().Validate(p);
        Assert.True(r.HasBlockingErrors);
        Assert.Contains(r.Diagnostics, d => d.Code == "LOCAL_FILE_EMPTY");
    }

    [Fact]
    public void Validate_NotAZip_Blocking()
    {
        var p = Path.Combine(_dir, "text.mtp");
        File.WriteAllText(p, "this is not a zip archive at all");
        var r = new LocalPreflightValidator().Validate(p);
        Assert.True(r.HasBlockingErrors);
        Assert.Contains(r.Diagnostics, d => d.Code == "LOCAL_NOT_A_ZIP");
    }

    [Fact]
    public void Validate_ZipWithAml_NoBlocking()
    {
        var r = new LocalPreflightValidator().Validate(Zip(withAml: true));
        Assert.False(r.HasBlockingErrors);
    }

    [Fact]
    public void Validate_ZipWithoutAml_WarnsButNotBlocking()
    {
        var r = new LocalPreflightValidator().Validate(Zip(withAml: false));
        Assert.False(r.HasBlockingErrors);
        Assert.Contains(r.Diagnostics, d => d.Code == "LOCAL_NO_AML_ENTRY" && !d.Blocking);
    }
}
