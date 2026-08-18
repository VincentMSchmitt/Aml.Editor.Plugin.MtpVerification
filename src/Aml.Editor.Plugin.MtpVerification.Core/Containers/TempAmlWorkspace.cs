using System.Diagnostics;

namespace Aml.Editor.Plugin.MtpVerification.Core.Containers;

/// <summary>
/// Owns the temp copies of embedded AML files this plugin hands to the editor. Copies land in a
/// per-process session folder under %TEMP% so they can be removed as a unit: the individual file
/// once the editor stops showing it, the whole folder when the plugin terminates or the editor
/// closes. Deletes are best-effort and silent by design — the host can still hold a copy open at
/// the moment we try, and losing that race must never surface as an error to the user;
/// <see cref="SweepOrphanedSessions"/> picks up whatever an earlier run left behind, including a
/// run that crashed before it could clean up after itself.
/// </summary>
public static class TempAmlWorkspace
{
    /// <summary>Lower-case to match the folder names the other AML Editor plugins use under
    /// %TEMP% (aml.editor.plugin.amldraw, aml.editor.plugin.docgen, …).</summary>
    private const string RootFolderName = "aml.editor.plugin.mtpverification";

    /// <summary>Backstop for a session folder whose owning process id has since been reused by an
    /// unrelated process — without it such a folder would never look abandoned.</summary>
    private static readonly TimeSpan MaxSessionAge = TimeSpan.FromDays(7);

    private static readonly object Gate = new();
    private static string? _sessionRoot;

    /// <summary>Parent of every session folder — the boundary <see cref="IsTempCopy"/> checks.</summary>
    public static string Root { get; } = Path.Combine(Path.GetTempPath(), RootFolderName);

    /// <summary>This process's session folder, created on first use and recreated after a
    /// <see cref="CleanupSession"/> if the plugin is activated again.</summary>
    public static string SessionRoot
    {
        get
        {
            lock (Gate)
            {
                _sessionRoot ??= Path.Combine(Root, $"session-{Environment.ProcessId}-{Guid.NewGuid():N}");
                Directory.CreateDirectory(_sessionRoot);
                return _sessionRoot;
            }
        }
    }

    /// <summary>A fresh, unused path inside this session's folder. Nothing is written yet.</summary>
    public static string CreateFilePath() =>
        Path.Combine(SessionRoot, $"mtp-aml-{Guid.NewGuid():N}.aml");

    /// <summary>
    /// Whether <paramref name="path"/> is one of our own temp copies. The guard that keeps
    /// <see cref="TryDelete"/> away from the user's own files: a bare .aml opened in place is
    /// handed to the editor unchanged, so the path flowing through the open/close bookkeeping is
    /// not always a copy we made.
    /// </summary>
    public static bool IsTempCopy(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            return Path.GetFullPath(path).StartsWith(
                Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return false; // unusable path — certainly not something we created
        }
    }

    /// <summary>Deletes one of our temp copies. No-op for anything else.</summary>
    public static void TryDelete(string? path)
    {
        if (!IsTempCopy(path)) return;
        try { File.Delete(path!); } catch (Exception) { /* still open, or already gone */ }
    }

    /// <summary>Drops this session's whole folder. A later extract simply starts a new one.</summary>
    public static void CleanupSession()
    {
        string? root;
        lock (Gate)
        {
            root = _sessionRoot;
            _sessionRoot = null;
        }
        if (root is null) return;
        try { Directory.Delete(root, recursive: true); } catch (Exception) { /* see class remarks */ }
    }

    /// <summary>
    /// Removes session folders left by editor runs that are no longer alive. Called on
    /// activation, so a crashed run is cleaned up by the next one.
    /// </summary>
    public static void SweepOrphanedSessions()
    {
        try
        {
            string? ours;
            lock (Gate) ours = _sessionRoot;

            if (Directory.Exists(Root))
            {
                foreach (var dir in Directory.EnumerateDirectories(Root))
                {
                    if (string.Equals(dir, ours, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!IsAbandoned(dir)) continue;
                    try { Directory.Delete(dir, recursive: true); } catch (Exception) { }
                }
            }
        }
        catch (Exception)
        {
            // Sweeping is opportunistic housekeeping; never let it break activation.
        }
    }

    /// <summary>
    /// A session folder is abandoned once the editor process that created it is gone. The name
    /// carries that process id (<c>session-{pid}-{guid}</c>), which keeps a second editor running
    /// concurrently from having its live temp copies deleted out from under it.
    /// </summary>
    private static bool IsAbandoned(string sessionDir)
    {
        try
        {
            if (DateTime.UtcNow - Directory.GetLastWriteTimeUtc(sessionDir) > MaxSessionAge) return true;

            var parts = Path.GetFileName(sessionDir).Split('-');
            if (parts.Length < 3 || parts[0] != "session" || !int.TryParse(parts[1], out var pid))
                return true; // not a folder we recognise — ours are all named this way

            if (pid == Environment.ProcessId) return false; // an earlier cycle of this same editor run

            using var process = Process.GetProcessById(pid);
            return process.HasExited;
        }
        catch (ArgumentException)
        {
            return true; // no process with that id — the run that owned this folder is over
        }
        catch (Exception)
        {
            return false; // can't tell (access denied, …) — leave it for a later sweep
        }
    }
}
