using Aml.Editor.Plugin.MtpVerification.Core.Containers;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests;

/// <summary>
/// Deliberately avoids <see cref="TempAmlWorkspace.CleanupSession"/>: it drops the session folder
/// this whole test run shares, which would race any other test class extracting a container at the
/// same moment. The sweep test below stands in for it — it exercises the same delete path against
/// a folder this process does not own.
/// </summary>
public class TempAmlWorkspaceTests
{
    [Fact]
    public void CreateFilePath_stays_inside_the_workspace_root()
    {
        var path = TempAmlWorkspace.CreateFilePath();

        Assert.StartsWith(TempAmlWorkspace.Root, path, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(".aml", path);
        Assert.True(Directory.Exists(Path.GetDirectoryName(path)));
        Assert.False(File.Exists(path)); // a path only — nothing written yet
    }

    [Fact]
    public void IsTempCopy_rejects_files_the_user_owns()
    {
        Assert.True(TempAmlWorkspace.IsTempCopy(TempAmlWorkspace.CreateFilePath()));

        Assert.False(TempAmlWorkspace.IsTempCopy(null));
        Assert.False(TempAmlWorkspace.IsTempCopy(""));
        Assert.False(TempAmlWorkspace.IsTempCopy(Path.Combine(Path.GetTempPath(), "user-file.aml")));
        Assert.False(TempAmlWorkspace.IsTempCopy(TempAmlWorkspace.Root)); // the root itself is not a copy
    }

    [Fact]
    public void TryDelete_removes_our_copy_and_leaves_everything_else_alone()
    {
        var ours = TempAmlWorkspace.CreateFilePath();
        File.WriteAllText(ours, "<CAEXFile />");

        var theirs = Path.Combine(Path.GetTempPath(), $"user-{Guid.NewGuid():N}.aml");
        File.WriteAllText(theirs, "<CAEXFile />");

        try
        {
            TempAmlWorkspace.TryDelete(ours);
            TempAmlWorkspace.TryDelete(theirs);

            Assert.False(File.Exists(ours));
            Assert.True(File.Exists(theirs));
        }
        finally
        {
            File.Delete(theirs);
        }
    }

    [Fact]
    public void TryDelete_is_a_no_op_for_a_path_that_is_already_gone()
    {
        TempAmlWorkspace.TryDelete(TempAmlWorkspace.CreateFilePath()); // never created
        TempAmlWorkspace.TryDelete(null);
    }

    [Fact]
    public void SweepOrphanedSessions_drops_dead_sessions_and_keeps_the_live_one()
    {
        // Our own session folder, which the sweep must recognise as still in use.
        var live = TempAmlWorkspace.CreateFilePath();
        File.WriteAllText(live, "<CAEXFile />");

        // A session folder whose owning process id cannot be running (Windows process ids are far
        // below int.MaxValue), standing in for an editor run that ended without cleaning up.
        var dead = Path.Combine(TempAmlWorkspace.Root, $"session-{int.MaxValue}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dead);
        File.WriteAllText(Path.Combine(dead, "mtp-aml-leftover.aml"), "<CAEXFile />");

        try
        {
            TempAmlWorkspace.SweepOrphanedSessions();

            Assert.False(Directory.Exists(dead));
            Assert.True(File.Exists(live));
        }
        finally
        {
            TempAmlWorkspace.TryDelete(live);
            if (Directory.Exists(dead)) Directory.Delete(dead, recursive: true);
        }
    }
}
