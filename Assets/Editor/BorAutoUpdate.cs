using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Keeps the project in sync with GitHub without any manual commands.
/// On editor load (once per session) and via Bor -> Update From GitHub
/// it runs a quiet `git pull` in the project root when the project is
/// a git clone, which is exactly what Unity Hub "Add from repository"
/// creates. Result is reported in the Console. Local changes are
/// never touched: pull is fast-forward only, so a conflict simply
/// reports an error instead of merging anything.
/// </summary>
[InitializeOnLoad]
public static class BorAutoUpdate
{
    private static readonly ConcurrentQueue<string> PendingLogs =
        new ConcurrentQueue<string>();
    private static bool _ranThisSession;
    private static bool _running;

    static BorAutoUpdate()
    {
        EditorApplication.update += DrainLogs;
        EditorApplication.delayCall += () =>
        {
            if (_ranThisSession) return;
            _ranThisSession = true;
            Pull();
        };
    }

    [MenuItem("Bor/Update From GitHub")]
    public static void Pull()
    {
        if (_running) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Bor: update skipped while Play mode is active. " +
                             "Stop Play, then Bor -> Update From GitHub.");
            return;
        }

        string root = Directory.GetParent(Application.dataPath).FullName;
        if (!Directory.Exists(Path.Combine(root, ".git")) &&
            !File.Exists(Path.Combine(root, ".git")))
        {
            Debug.Log("Bor: project is not a git clone, auto-update skipped.");
            return;
        }

        _running = true;
        Task.Run(() =>
        {
            try
            {
                var start = new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = "pull --ff-only",
                    WorkingDirectory = root,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using (Process process = Process.Start(start))
                {
                    string stdout = process.StandardOutput.ReadToEnd();
                    string stderr = process.StandardError.ReadToEnd();
                    process.WaitForExit();
                    string output = (stdout + stderr).Trim();
                    if (process.ExitCode == 0)
                    {
                        if (output.IndexOf("Already up to date", StringComparison.OrdinalIgnoreCase) >= 0)
                            PendingLogs.Enqueue("Bor: project already up to date with GitHub.");
                        else
                            PendingLogs.Enqueue("Bor: project updated from GitHub. " +
                                                "Wait for Unity to finish compiling, then run " +
                                                "Bor -> Build Main Scene before Play.");
                    }
                    else
                    {
                        // Loud failure: a silent no-update once cost a full
                        // debugging round. Full git output goes to the
                        // Console as an error and into a dialog.
                        PendingLogs.Enqueue("Bor: UPDATE FAILED (exit " + process.ExitCode +
                                            "). The project was NOT updated. git said: " + output);
                    }
                }
            }
            catch (Exception e)
            {
                PendingLogs.Enqueue("Bor: UPDATE FAILED, could not run git: " + e.Message +
                                    ". Is Git installed and on PATH? The project was NOT updated.");
            }
            finally
            {
                _running = false;
            }
        });
    }

    private static string FirstLine(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        int nl = text.IndexOf('\n');
        return nl >= 0 ? text.Substring(0, nl).Trim() : text.Trim();
    }

    private static void DrainLogs()
    {
        string message;
        while (PendingLogs.TryDequeue(out message))
        {
            if (message.IndexOf("UPDATE FAILED", StringComparison.Ordinal) >= 0)
            {
                Debug.LogError(message);
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                    EditorUtility.DisplayDialog("Bor: update failed",
                        "The project was NOT updated from GitHub.\n\n" + message +
                        "\n\nClose Unity, reopen the project from Unity Hub, " +
                        "and watch the Console for the Bor update result.",
                        "OK");
            }
            else if (message.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     message.IndexOf("could not", StringComparison.OrdinalIgnoreCase) >= 0)
                Debug.LogWarning(message);
            else
                Debug.Log(message);
        }
    }
}
