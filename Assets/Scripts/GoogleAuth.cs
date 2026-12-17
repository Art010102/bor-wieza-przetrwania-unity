using System;
using System.IO;
using UnityEngine;

#if BOR_PLAYGAMES
using GooglePlayGames;
using GooglePlayGames.BasicApi;
using GooglePlayGames.BasicApi.SavedGame;
#endif

/// <summary>
/// Google sign-in and cloud save structure.
///
/// The Google Play Games Services plugin is an EXTERNAL package: the
/// user imports it into Unity (Assets -> Import Package, or the
/// .unitypackage from the play-games-plugin-for-unity releases) and
/// then adds the scripting define symbol BOR_PLAYGAMES under
/// Player Settings -> Other Settings -> Scripting Define Symbols.
/// Every plugin call lives inside "#if BOR_PLAYGAMES", so this file
/// (and the whole project) compiles and runs WITHOUT the plugin: in
/// that mode sign-in is a local stub profile and "cloud" saves go to a
/// local file, which keeps the game fully playable offline.
///
/// With the plugin, cloud save uses Play Games Saved Games with the
/// snapshot name "bor-world-main" - the same world JSON as the local
/// save (SaveSystem), matching the web version's Drive appData design:
/// one world file, newer wins.
/// </summary>
public class GoogleAuth : MonoBehaviour
{
    public static GoogleAuth Instance { get; private set; }

    /// <summary>Play Games Saved Games snapshot name (shared with the web version).</summary>
    public const string SnapshotName = "bor-world-main";

    public bool IsSignedIn { get; private set; }
    public string PlayerName { get; private set; } = "";
    public string PlayerId { get; private set; } = "";

    public event Action<bool> OnSignInChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private string LocalCloudPath => Path.Combine(Application.persistentDataPath, "bor-world-main.json");

    // ---- Sign-in ----

    public void SignIn()
    {
#if BOR_PLAYGAMES
        PlayGamesPlatform.Activate();
        PlayGamesPlatform.Instance.Authenticate(status =>
        {
            IsSignedIn = status == SignInStatus.Success;
            if (IsSignedIn)
            {
                PlayerName = PlayGamesPlatform.Instance.GetUserDisplayName();
                PlayerId = PlayGamesPlatform.Instance.GetUserId();
            }
            OnSignInChanged?.Invoke(IsSignedIn);
        });
#else
        // Stub mode (no plugin): a local profile so menus and cloud-save
        // code paths can be exercised without a Google account.
        IsSignedIn = true;
        PlayerName = "Local Borys";
        PlayerId = "local";
        Debug.Log("GoogleAuth: stub sign-in (BOR_PLAYGAMES not defined).");
        OnSignInChanged?.Invoke(IsSignedIn);
#endif
    }

    public void SignOut()
    {
#if BOR_PLAYGAMES
        if (PlayGamesPlatform.Instance != null) PlayGamesPlatform.Instance.SignOut();
#endif
        IsSignedIn = false;
        PlayerName = "";
        PlayerId = "";
        OnSignInChanged?.Invoke(false);
    }

    // ---- Cloud save (Saved Games snapshot "bor-world-main") ----

    /// <summary>Uploads a world JSON. Returns false when signed out.</summary>
    public bool SaveCloud(string json)
    {
        if (!IsSignedIn || string.IsNullOrEmpty(json)) return false;
#if BOR_PLAYGAMES
        ISavedGameClient client = PlayGamesPlatform.Instance.SavedGame;
        client.OpenWithAutomaticConflictResolution(SnapshotName, DataSource.ReadCacheOrNetwork,
            ConflictResolutionStrategy.UseLongestPlaytime, (openStatus, game) =>
            {
                if (openStatus != SavedGameRequestStatus.Success) return;
                var update = new SavedGameMetadataUpdate.Builder()
                    .WithUpdatedPlayedTime(TimeSpan.FromSeconds(Time.realtimeSinceStartup))
                    .Build();
                byte[] bytes = System.Text.Encoding.UTF8.GetBytes(json);
                client.CommitUpdate(game, update, bytes, (commitStatus, updated) =>
                {
                    if (commitStatus != SavedGameRequestStatus.Success)
                        Debug.LogWarning("GoogleAuth: cloud save commit failed: " + commitStatus);
                });
            });
        return true;
#else
        try
        {
            File.WriteAllText(LocalCloudPath, json);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("GoogleAuth: local cloud save failed: " + e.Message);
            return false;
        }
#endif
    }

    /// <summary>Downloads the world JSON; callback receives null when there is no cloud save.</summary>
    public void LoadCloud(Action<string> onLoaded)
    {
        if (!IsSignedIn) { onLoaded?.Invoke(null); return; }
#if BOR_PLAYGAMES
        ISavedGameClient client = PlayGamesPlatform.Instance.SavedGame;
        client.OpenWithAutomaticConflictResolution(SnapshotName, DataSource.ReadCacheOrNetwork,
            ConflictResolutionStrategy.UseLongestPlaytime, (openStatus, game) =>
            {
                if (openStatus != SavedGameRequestStatus.Success) { onLoaded?.Invoke(null); return; }
                client.ReadBinaryData(game, (readStatus, bytes) =>
                {
                    if (readStatus != SavedGameRequestStatus.Success || bytes == null || bytes.Length == 0)
                    {
                        onLoaded?.Invoke(null);
                        return;
                    }
                    onLoaded?.Invoke(System.Text.Encoding.UTF8.GetString(bytes));
                });
            });
#else
        try
        {
            onLoaded?.Invoke(File.Exists(LocalCloudPath) ? File.ReadAllText(LocalCloudPath) : null);
        }
        catch (Exception e)
        {
            Debug.LogWarning("GoogleAuth: local cloud load failed: " + e.Message);
            onLoaded?.Invoke(null);
        }
#endif
    }

    /// <summary>Convenience: push the current local save file to the cloud.</summary>
    public void SyncCurrentSaveToCloud()
    {
        string json = SaveSystem.ReadSaveJson();
        if (json != null) SaveCloud(json);
    }
}
