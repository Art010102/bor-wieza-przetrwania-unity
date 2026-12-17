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
/// it syncs the project root to origin/main when the project is a git
/// clone, which is exactly what Unity Hub "Add from repository"
/// creates. The repo is the source of truth and no code is edited in
/// this clone, so tracked files are hard-reset to origin/main when
/// behind (untracked downloads and the built scene are preserved).
/// Old and new commit SHAs are logged; failure is a loud dialog.
/// </summary>
[InitializeOnLoad]
public static class BorAutoUpdate
{
    private static readonly ConcurrentQueue<string> PendingLogs =
        new ConcurrentQueue<string>();
    private static bool _running;
    private const string SessionKey = "BorAutoUpdateRan";

    static BorAutoUpdate()
    {
        EditorApplication.update += DrainLogs;
        EditorApplication.delayCall += () =>
        {
            // SessionState survives the domain reload that a script
            // update itself triggers, so the sync runs once per
            // editor session, not once per reload.
            if (SessionState.GetBool(SessionKey, false)) return;
            SessionState.SetBool(SessionKey, true);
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
                // Decisive sync: this clone is a play-only copy, the
                // repo is the source of truth, and the user never
                // edits code locally. A plain ff-only pull can be
                // blocked forever by tracked files Unity rewrote on
                // import, leaving the editor silently on old code
                // (observed 2026-12-17: texture/animation commit
                // never landed, Play still ran the previous build).
                // Fetch, compare SHAs, and hard-reset tracked files
                // to origin/main when behind. Untracked files
                // (downloaded models, sounds, textures, the built
                // scene, Library) are preserved by reset --hard.
                string before = Git(root, "rev-parse --short HEAD", out int c1);
                string fetchOut = Git(root, "fetch origin main", out int c2);
                if (c1 != 0 || c2 != 0)
                {
                    PendingLogs.Enqueue("Bor: UPDATE FAILED (fetch). The project was NOT updated. git said: " +
                                        (before + " " + fetchOut).Trim());
                    return;
                }
                string remote = Git(root, "rev-parse --short origin/main", out int c3);
                if (c3 != 0)
                {
                    PendingLogs.Enqueue("Bor: UPDATE FAILED (no origin/main). The project was NOT updated. git said: " + remote);
                    return;
                }
                if (before == remote)
                {
                    PendingLogs.Enqueue("Bor: project already up to date with GitHub at " + before + ".");
                    return;
                }
                string resetOut = Git(root, "reset --hard origin/main", out int c4);
                if (c4 != 0)
                {
                    PendingLogs.Enqueue("Bor: UPDATE FAILED (reset " + before + " -> " + remote +
                                        "). The project was NOT updated. git said: " + resetOut);
                    return;
                }
                PendingLogs.Enqueue("Bor: project updated from GitHub " + before + " -> " + remote +
                                    ". Wait for Unity to finish compiling, then run " +
                                    "Bor -> Build Main Scene before Play.");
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

    private static string Git(string root, string arguments, out int exitCode)
    {
        var start = new ProcessStartInfo
        {
            FileName = "git",
            Arguments = arguments,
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
            exitCode = process.ExitCode;
            return (stdout + stderr).Trim();
        }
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
