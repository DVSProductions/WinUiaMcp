using System.Diagnostics;
using Microsoft.Win32;

namespace WinUiaMcp.Setup;

/// <summary>
/// Per-user install: the exe in %LOCALAPPDATA%\Programs\WinUiaMcp, and an Apps &amp; features entry under HKCU.
/// No program is started. The folder and the registry root come from <see cref="SetupEnvironment"/>, so tests and the
/// sandbox never touch the real ones.
/// </summary>
internal static class Installer
{
    public const string KeyName = "WinUiaMcp";
    public const string Publisher = "Valentino Saitz";
    public const string RunOnceName = "WinUiaMcpUninstall";
    private const string OldMarker = ".old-";

    public static bool IsInstalledLocation(SetupEnvironment env, string? exePath)
        => exePath is not null && string.Equals(Path.GetFullPath(exePath), Path.GetFullPath(env.InstalledExe), StringComparison.OrdinalIgnoreCase);

    /// <summary>Deletes leftover <c>WinUiaMcp.exe.old-*</c> files that nothing holds any more. Best effort, never throws.</summary>
    public static int CleanupOld(string directory)
    {
        var n = 0;
        try
        {
            if (!Directory.Exists(directory)) return 0;
            foreach (var f in Directory.EnumerateFiles(directory, "*" + OldMarker + "*"))
            {
                try { File.Delete(f); n++; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* still running or open */ }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return n;
    }

    /// <summary>The installed version: the Apps &amp; features entry's, else the file's; null when nothing is installed.</summary>
    public static string? InstalledVersion(SetupEnvironment env)
    {
        if (!File.Exists(env.InstalledExe)) return null;
        using var key = Registry.CurrentUser.OpenSubKey(env.UninstallRootKey + "\\" + KeyName);
        if (key?.GetValue("DisplayVersion") is string v && v.Length > 0) return v;
        var fv = FileVersionInfo.GetVersionInfo(env.InstalledExe).ProductVersion;
        return string.IsNullOrEmpty(fv) ? "unknown" : fv.Split('+')[0];
    }

    /// <summary>Copies <paramref name="source"/> to the install location (a running copy is renamed out of the way first)
    /// and writes the Apps &amp; features entry. Returns the installed path.</summary>
    public static string Install(SetupEnvironment env, string source, TextWriter output)
    {
        var target = env.InstalledExe;
        CancelScheduledRemoval(env);          // a reinstall before the next sign-in must not be wiped by an earlier uninstall
        Directory.CreateDirectory(env.InstallDirectory);
        CleanupOld(env.InstallDirectory);
        if (!IsInstalledLocation(env, source))
        {
            try { File.Copy(source, target, overwrite: true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A client runs the installed copy: it cannot be overwritten, but Windows lets a running exe be renamed.
                if (!File.Exists(target)) throw;
                var old = target + OldMarker + Stamp();
                File.Move(target, old);
                output.WriteLine($"The installed copy is in use; moved it to {Path.GetFileName(old)} (removed later) and copied the new one.");
                File.Copy(source, target, overwrite: true);
            }
            output.WriteLine($"Installed {target}");
        }
        WriteUninstallEntry(env, target);
        return target;
    }

    public static void WriteUninstallEntry(SetupEnvironment env, string exe)
    {
        using var key = Registry.CurrentUser.CreateSubKey(env.UninstallRootKey + "\\" + KeyName);
        key.SetValue("DisplayName", "WinUiaMcp");
        key.SetValue("DisplayVersion", SetupCommand.Version());
        key.SetValue("Publisher", Publisher);
        key.SetValue("InstallLocation", Path.GetDirectoryName(exe)!);
        key.SetValue("DisplayIcon", exe);
        key.SetValue("EstimatedSize", (int)Math.Max(1, new FileInfo(exe).Length / 1024), RegistryValueKind.DWord);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        key.SetValue("UninstallString", $"\"{exe}\" uninstall");
    }

    public static bool RemoveUninstallEntry(SetupEnvironment env)
    {
        using var root = Registry.CurrentUser.OpenSubKey(env.UninstallRootKey, writable: true);
        if (root?.OpenSubKey(KeyName) is null) return false;
        root.DeleteSubKeyTree(KeyName);
        return true;
    }

    /// <summary>
    /// Removes the win-uia entry from every client config that exists, the Apps &amp; features entry, and the files in the install
    /// folder. The running exe cannot be deleted while it runs and no program may be started to do it later, so it is renamed to
    /// <c>WinUiaMcp.exe.old-&lt;stamp&gt;</c>, and the folder with that one file is named in the output. Returns true when everything
    /// went through (a refused config file makes it false).
    /// </summary>
    public static bool Uninstall(SetupEnvironment env, string? runningExe, TextWriter output)
    {
        var ok = true;
        foreach (var c in McpClient.All(env).Where(c => File.Exists(c.ConfigPath)))
        {
            var r = ConfigEditor.Remove(c);
            if (r.Outcome != Outcome.NotPresent) output.WriteLine($"{c.Name,-18} {r.Message}");
            ok &= !r.Failed;
        }

        if (RemoveUninstallEntry(env)) output.WriteLine("Removed the Apps & features entry.");

        var dir = env.InstallDirectory;
        var leftovers = new List<string>();
        if (Directory.Exists(dir))
        {
            foreach (var f in Directory.EnumerateFiles(dir))
            {
                if (TryDelete(f)) continue;
                if (TryRename(f, out var old) && TryDelete(old)) continue;
                leftovers.Add(old ?? f);
            }
            try { if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); } catch (IOException) { }
        }
        if (leftovers.Count == 0) output.WriteLine($"Removed {dir}");
        else
        {
            output.WriteLine($"Removed the files in {dir} except {string.Join(", ", leftovers.Select(Path.GetFileName))}, which Windows does not let a running program delete.");
            if (ScheduleFolderRemoval(env, dir, out var why))
            {
                output.WriteLine("The folder is removed at your next sign-in: Windows runs one RunOnce command for it, which starts cmd.exe, then forgets it.");
            }
            else
            {
                output.WriteLine($"Could not schedule its removal ({why}).");
                output.WriteLine($"Delete the folder {dir} when you like; nothing uses it any more (a later install clears it too).");
            }
        }
        return ok;
    }

    /// <summary>The one place a command line is built. Windows runs it at the next sign-in; this program starts nothing itself.
    /// The folder must be exactly the install folder the installer manages and free of anything a command line could misread.</summary>
    public static bool ScheduleFolderRemoval(SetupEnvironment env, string folder, out string reason)
    {
        var checkedFolder = CheckedInstallFolder(env, folder, out reason);
        if (checkedFolder is null) return false;
        var command = $"\"{Path.Combine(Environment.SystemDirectory, "cmd.exe")}\" /c rmdir /s /q \"{checkedFolder}\"";
        using var key = Registry.CurrentUser.CreateSubKey(env.RunOnceRootKey);
        key.SetValue(RunOnceName, command, RegistryValueKind.String);   // absolute path: nothing to expand
        return true;
    }

    /// <summary>The folder, normalized, or null (with the reason) when it is anything but the managed install folder.</summary>
    internal static string? CheckedInstallFolder(SetupEnvironment env, string folder, out string reason)
    {
        reason = "";
        if (string.IsNullOrWhiteSpace(folder)) { reason = "no folder"; return null; }
        if (folder.IndexOfAny(['"', '&', '|', '<', '>', '^', '%', '\'', '\r', '\n', '\0']) >= 0) { reason = "the path has a character a command line could misread"; return null; }
        if (folder.Split('\\', '/').Contains("..")) { reason = "the path has a .. part"; return null; }
        string full, managed;
        try { full = Path.GetFullPath(folder).TrimEnd('\\'); managed = Path.GetFullPath(env.ManagedInstallDirectory).TrimEnd('\\'); }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException) { reason = "the path is not valid"; return null; }
        if (managed.IndexOfAny(['"', '&', '|', '<', '>', '^', '%']) >= 0) { reason = "the install folder's own path has a character a command line could misread"; return null; }
        if (!string.Equals(full, managed, StringComparison.OrdinalIgnoreCase)) { reason = "it is not the install folder"; return null; }
        if (string.Equals(Path.GetPathRoot(full)?.TrimEnd('\\'), full, StringComparison.OrdinalIgnoreCase)) { reason = "it is a drive root"; return null; }
        if (!string.Equals(Path.GetFileName(full), "WinUiaMcp", StringComparison.OrdinalIgnoreCase)) { reason = "it is not a WinUiaMcp folder"; return null; }
        return managed;   // the installer's own spelling, not the caller's
    }

    /// <summary>Removes a pending cleanup, so that installing again before the next sign-in is not wiped by it.</summary>
    public static void CancelScheduledRemoval(SetupEnvironment env)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(env.RunOnceRootKey, writable: true);
            key?.DeleteValue(RunOnceName, throwOnMissingValue: false);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException) { }
    }

    private static bool TryDelete(string path)
    {
        try { File.Delete(path); return !File.Exists(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    private static bool TryRename(string path, out string? renamed)
    {
        renamed = null;
        // Already an .old file: leave it be.
        var old = path.Contains(OldMarker, StringComparison.Ordinal) ? path : path + OldMarker + Stamp();
        try { if (old != path) File.Move(path, old); renamed = old; return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    private static string Stamp() => DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
}
