using System.IO.Compression;
using System.Text;
using Aml.Editor.Plugin.MtpVerification.Core.Exceptions;
using Aml.Editor.Plugin.MtpVerification.Core.Services;
using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests;

public class MtpContainerReaderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mtp-rd-" + Guid.NewGuid());
    public MtpContainerReaderTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private const string MinimalAml = """
        <?xml version="1.0" encoding="utf-8"?>
        <CAEXFile SchemaVersion="3.0" FileName="root.aml"
                  xmlns="http://www.dke.de/CAEX">
          <InstanceHierarchy Name="TestModule">
            <InternalElement Name="Communication" ID="1" />
            <InternalElement Name="Services" ID="2" />
          </InstanceHierarchy>
        </CAEXFile>
        """;

    private string BuildMtp(string amlContent, string amlEntryName = "root.aml")
    {
        var path = Path.Combine(_dir, "module.mtp");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        var entry = zip.CreateEntry(amlEntryName);
        using var s = new StreamWriter(entry.Open(), Encoding.UTF8);
        s.Write(amlContent);
        return path;
    }

    [Fact]
    public void Read_ValidContainer_ExtractsContext()
    {
        var ctx = new MtpContainerReader().Read(BuildMtp(MinimalAml));

        Assert.EndsWith("module.mtp", ctx.ContainerPath);
        Assert.Equal("TestModule", ctx.ModuleName);
        Assert.Equal(2, ctx.AspectCount);
        Assert.False(string.IsNullOrEmpty(ctx.CaexVersion));
    }

    [Fact]
    public void Read_NoAmlEntry_Throws()
    {
        var path = Path.Combine(_dir, "noaml.mtp");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            zip.CreateEntry("readme.txt");
        Assert.Throws<ContainerFormatException>(() => new MtpContainerReader().Read(path));
    }

    [Fact]
    public void Read_MalformedAml_Throws()
    {
        Assert.Throws<ContainerFormatException>(
            () => new MtpContainerReader().Read(BuildMtp("<not-caex></nope>")));
    }

    [Fact]
    public void Read_NotAZipFile_Throws()
    {
        var path = Path.Combine(_dir, "corrupt.mtp");
        File.WriteAllText(path, "this is not a zip archive");

        Assert.Throws<ContainerFormatException>(() => new MtpContainerReader().Read(path));
    }

    [Fact]
    public void ExtractEmbeddedAml_ValidContainer_WritesReadableAmlFile()
    {
        var extractedPath = new MtpContainerReader().ExtractEmbeddedAml(BuildMtp(MinimalAml));

        Assert.True(File.Exists(extractedPath));
        Assert.EndsWith(".aml", extractedPath);

        var doc = CAEXDocument.LoadFromFile(extractedPath);
        Assert.Equal("TestModule", doc.CAEXFile?.InstanceHierarchy?.FirstOrDefault()?.Name);
    }

    [Fact]
    public void ExtractEmbeddedAml_NoAmlEntry_Throws()
    {
        var path = Path.Combine(_dir, "noaml2.mtp");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            zip.CreateEntry("readme.txt");
        Assert.Throws<ContainerFormatException>(() => new MtpContainerReader().ExtractEmbeddedAml(path));
    }

    [Fact]
    public void ExtractEmbeddedAml_NotAZipFile_Throws()
    {
        var path = Path.Combine(_dir, "corrupt2.mtp");
        File.WriteAllText(path, "this is not a zip archive");

        Assert.Throws<ContainerFormatException>(() => new MtpContainerReader().ExtractEmbeddedAml(path));
    }

    [Theory]
    [InlineData("model.aml", true)]
    [InlineData("Model.AML", true)]
    [InlineData("module.mtp", false)]
    [InlineData("module.amlx", false)]
    [InlineData("module.zip", false)]
    public void IsBareAmlFile_DetectsExtension(string path, bool expected)
    {
        Assert.Equal(expected, new MtpContainerReader().IsBareAmlFile(path));
    }

    [Fact]
    public void Read_BareAmlFile_ExtractsContext()
    {
        var path = Path.Combine(_dir, "direct.aml");
        File.WriteAllText(path, MinimalAml);

        var ctx = new MtpContainerReader().Read(path);

        Assert.Equal(path, ctx.ContainerPath);
        Assert.Equal("TestModule", ctx.ModuleName);
        Assert.Equal(2, ctx.AspectCount);
        Assert.False(string.IsNullOrEmpty(ctx.CaexVersion));
    }

    [Fact]
    public void Read_BareAmlFile_Malformed_Throws()
    {
        var path = Path.Combine(_dir, "bad-direct.aml");
        File.WriteAllText(path, "<not-caex></nope>");

        Assert.Throws<ContainerFormatException>(() => new MtpContainerReader().Read(path));
    }
}
