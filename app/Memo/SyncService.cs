using System.Diagnostics;
using System.Threading.Tasks;
using System;

namespace Memo;

public static class SyncService
{
    private static bool Git(string args)
    {
        var info = new ProcessStartInfo("git", $"-C \"{NotesExporter.NotesRoot}\" {args}")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        info.Environment["GIT_TERMINAL_PROMPT"] = "0";   // fail instead of waiting for a password

        try
        {
            using var process = Process.Start(info)!;
            if (!process.WaitForExit(15000))
            {
                process.Kill(true);
                return false;
            }
            return process.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)   // git not found
        {
            return false;
        }
    }

    public static bool Pull() => Git("pull --ff-only");

    public static bool CommitAndPush()
    {
        if (!Git("add -A")) return false;

        // "diff --quiet" succeeds only when nothing is staged
        if (!Git("diff --cached --quiet") && !Git("commit -m \"notes update\""))
            return false;

        return Git("push");
    }

    private static bool syncing;

    public static async Task<bool> PushAsync()
    {
        if (syncing) return false;
        syncing = true;
        try { return await Task.Run(CommitAndPush); }   // keeps the UI responsive
        finally { syncing = false; }
    }

    public static async Task<bool> PullAsync()
    {
        if (syncing) return false;
        syncing = true;
        try { return await Task.Run(Pull); }
        finally { syncing = false; }
    }

    public static bool ViewOnly => Environment.MachineName.Equals(
    "DREW_LAPTOP", StringComparison.OrdinalIgnoreCase);
}
