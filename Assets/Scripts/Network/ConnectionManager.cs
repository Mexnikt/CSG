
using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ConnectionManager : MonoBehaviour
{
    public static ConnectionManager Instance { get; private set; }

    [SerializeField] private AudioSource joinAudio;
    [SerializeField] private AudioSource disconnectAudio;

    [SerializeField] private string gameSceneName = "Game";
    [SerializeField] private string menuSceneName = "MainMenu";
    [SerializeField] private int maxPlayers = 2;

    public ISession CurrentSession { get; private set; }
    public string JoinCode => CurrentSession?.Code;
    public int PlayerCount => CurrentSession?.PlayerCount ?? 0;
    public int MaxPlayers => maxPlayers;
    public bool IsHost => CurrentSession != null && CurrentSession.IsHost;

    public event Action<string> StatusChanged;
    public event Action LobbyChanged;      // someone joined or left
    public event Action LeftLobby;         // we left, or the host closed the lobby

    public string MenuSceneName => menuSceneName;
    public event Action HostLeftDuringGame;

    public int ConnectedPlayerCount
    {
        get
        {
            var nm = NetworkManager.Singleton;
            return (nm != null && nm.IsServer) ? nm.ConnectedClientsIds.Count : PlayerCount;
        }
    }

    public bool CanStartGame => IsHost && !gameStarted && ConnectedPlayerCount >= maxPlayers;

    private bool gameStarted;
    private bool networkSubscribed;
    private bool busy;
    private bool sceneEventsSubscribed;

    private void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // ---------- Public API ----------

    public async Task<string> HostGameAsync()
    {
        try
        {
            SetStatus("Connecting to services...");
            await InitializeServicesAsync();
            SubscribeNetworkEvents();

            var options = new SessionOptions
            {
                MaxPlayers = maxPlayers,
                IsPrivate = true
            }.WithRelayNetwork();

            CurrentSession = await MultiplayerService.Instance.CreateSessionAsync(options);
            SubscribeSessionEvents(CurrentSession);
            SubscribeSceneEvents();
            gameStarted = false;
            return CurrentSession.Code;
        }
        catch (Exception e)
        {
            SetStatus($"Host failed: {e.Message}");
            Debug.LogException(e);
            return null;
        }
    }

   private static void LogFull(string label, Exception e)
{
    // Shows the real reason hidden behind "Unexpected exception processing network metadata"
    for (var ex = e; ex != null; ex = ex.InnerException)
        Debug.LogError($"[Connection] {label}: {ex.GetType().Name}: {ex.Message}");
}

    private async Task EnsureCleanStateAsync()
    {
        if (CurrentSession != null) await LeaveAsync();

        var nm = NetworkManager.Singleton;
        if (nm != null && nm.ShutdownInProgress)
        {
            while (nm.ShutdownInProgress) await Task.Yield();
        }
    }

    public async Task<bool> JoinGameAsync(string code)
    {
        if (busy) return false;
        busy = true;
        try
        {
            await EnsureCleanStateAsync();
            SetStatus("Connecting to services...");
            await InitializeServicesAsync();
            SubscribeNetworkEvents();

            const int attempts = 3;
            for (int i = 1; i <= attempts; i++)
            {
                try
                {
                    CurrentSession = await MultiplayerService.Instance
                        .JoinSessionByCodeAsync(code.Trim().ToUpper());
                    SubscribeSessionEvents(CurrentSession);
                    SubscribeSceneEvents();
                    gameStarted = false;
                    return true;
                }
                catch (Exception e)
                {
                    LogFull($"Join attempt {i}/{attempts}", e);
                    await CleanupAfterFailureAsync();
                    if (i == attempts)
                    {
                        SetStatus("Join failed. Check the code and your network, then try again.");
                        return false;
                    }
                    SetStatus($"Retrying ({i}/{attempts})...");
                    await Task.Delay(1500);
                }
            }
            return false;
        }
        finally {
            busy = false;
        }
    }

    private async Task CleanupAfterFailureAsync()
    {
        var nm = NetworkManager.Singleton;
        if (nm != null && (nm.IsListening || nm.ShutdownInProgress))
        {
            UnsubscribeSceneEvents();
            nm.Shutdown();
            while (nm.ShutdownInProgress) await Task.Yield();
        }
        CurrentSession = null;
    }

    public async Task LeaveAsync()
    {
        var session = CurrentSession;
        CurrentSession = null;
        gameStarted = false;

        if (session != null)
        {
            UnsubscribeSceneEvents();
            UnsubscribeSessionEvents(session);
            try
            {
                if (session.IsHost) await session.AsHost().DeleteAsync();
                else await session.LeaveAsync();
            }
            catch (Exception e) { LogFull("Leave", e); }
        }
        // No manual NetworkManager.Shutdown() here: the session stops the network itself.

        LeftLobby?.Invoke();
    }

    /// Host only: loads the game scene for everyone.
    public async Task<bool> StartGameAsync()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsServer || !CanStartGame) return false;

        gameStarted = true;
        if (CurrentSession != null && CurrentSession.IsHost)
            CurrentSession.AsHost().IsLocked = true;

        if (LoadingScreen.Instance != null)
            await LoadingScreen.Instance.Show("Loading game...");

        nm.SceneManager.LoadScene(gameSceneName, LoadSceneMode.Single);
        return true;
    }

    /// Host only: sends everyone back to the lobby (the session stays alive).
    public async Task ReturnToLobbyAsync()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsServer || !gameStarted) return;   // also blocks double requests
        gameStarted = false;

        if (LoadingScreen.Instance != null)
            await LoadingScreen.Instance.Show("Returning to lobby...");

        // Unlock the session again so the lobby behaves like before
        if (CurrentSession != null && CurrentSession.IsHost)
        {
            try
            {
                var host = CurrentSession.AsHost();
                host.IsLocked = false;
                await host.SavePropertiesAsync();
            }
            catch (Exception e) { LogFull("Unlock session", e); }
        }

        nm.SceneManager.LoadScene(menuSceneName, LoadSceneMode.Single);
    }

    // ---------- Session events ----------

    private void SubscribeSessionEvents(ISession s)
    {
        s.PlayerJoined += OnPlayerJoined;
        s.PlayerHasLeft += OnPlayerHasLeft;
        s.Deleted += OnSessionGone;            // host closed the lobby
        s.RemovedFromSession += OnSessionGone; // we were kicked / lost connection
    }

    private void UnsubscribeSessionEvents(ISession s)
    {
        s.PlayerJoined -= OnPlayerJoined;
        s.PlayerHasLeft -= OnPlayerHasLeft;
        s.Deleted -= OnSessionGone;
        s.RemovedFromSession -= OnSessionGone;
    }

    private void OnPlayerJoined(string playerId) => LobbyChanged?.Invoke();
    private void OnPlayerHasLeft(string playerId) => LobbyChanged?.Invoke();

    private void OnSessionGone()
    {
        if (CurrentSession == null) return;   // we initiated it ourselves

        // The host vanished while a match is running: let the game UI show the win
        // instead of throwing the client straight to the menu.
        bool inGame = SceneManager.GetActiveScene().name == gameSceneName;
        if (inGame && !IsHost)
        {
            HostLeftDuringGame?.Invoke();   // GameOverUI ignores repeated calls
            return;
        }

        SetStatus("The lobby was closed.");
        _ = LeaveAsync();
        if (SceneManager.GetActiveScene().name != menuSceneName)
            SceneManager.LoadScene(menuSceneName);
    }

        // ---------- Scene events ----------

        private void SubscribeSceneEvents()
    {
        var sm = NetworkManager.Singleton != null ? NetworkManager.Singleton.SceneManager : null;
        if (sm == null || sceneEventsSubscribed) return;
        sm.OnSceneEvent += OnSceneEvent;
        sceneEventsSubscribed = true;
    }

    private void UnsubscribeSceneEvents()
    {
        var sm = NetworkManager.Singleton != null ? NetworkManager.Singleton.SceneManager : null;
        if (sm != null && sceneEventsSubscribed) sm.OnSceneEvent -= OnSceneEvent;
        sceneEventsSubscribed = false;
    }

    private async void OnSceneEvent(SceneEvent e)
    {
        if (e.SceneName != gameSceneName && e.SceneName != menuSceneName) return;
        var ls = LoadingScreen.Instance;
        if (ls == null) return;

        switch (e.SceneEventType)
        {
            case SceneEventType.Load:
                // Fires on every machine when it starts loading; show it for ourselves only
                if (e.ClientId == NetworkManager.Singleton.LocalClientId)
                    _ = ls.Show("Loading game...");
                break;

            case SceneEventType.LoadEventCompleted:
                // Everyone has finished loading. Short pause so it doesn't flicker, then fade out.
                await Task.Delay(400);
                _ = ls.Hide();
                break;
        }
    }

    // ---------- Internals ----------

    private async Task InitializeServicesAsync()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
        {
            var options = new InitializationOptions();
#if UNITY_EDITOR
            options.SetProfile("editor" + UnityEngine.Random.Range(0, 100000));
#endif
            await UnityServices.InitializeAsync(options);
        }

        if (!AuthenticationService.Instance.IsSignedIn)
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    private void SubscribeNetworkEvents()
    {
        if (networkSubscribed) return;
        var nm = NetworkManager.Singleton;
        nm.OnClientConnectedCallback += OnClientConnected;
        nm.OnClientDisconnectCallback += OnClientDisconnected;
        networkSubscribed = true;
    }

    private void OnClientConnected(ulong clientId)
    {
        if (joinAudio != null) joinAudio.Play();
        LobbyChanged?.Invoke();   // refresh the UI: Start can unlock now
    }

    private void OnClientDisconnected(ulong clientId)
    {
        if (disconnectAudio != null) disconnectAudio.Play();
        LobbyChanged?.Invoke();

        // Only relevant on a client when the host vanishes
        var nm = NetworkManager.Singleton;
        if (nm != null && !nm.IsServer && clientId == NetworkManager.ServerClientId)
            OnSessionGone();
    }

    private void SetStatus(string msg)
    {
        Debug.Log($"[Connection] {msg}");
        StatusChanged?.Invoke(msg);
    }
}