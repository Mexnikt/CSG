using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuUI : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject optionPanel;
    [SerializeField] private GameObject clientPanel;
    [SerializeField] private GameObject clientLobbyPanel;
    [SerializeField] private GameObject hostPanel;

    [Header("Main menu panel")]
    [SerializeField] private Button playButton;
    [SerializeField] private Button exitButton;

    [Header("Option panel")]
    [SerializeField] private Button hostButton;
    [SerializeField] private Button clientButton;
    [SerializeField] private Button optionReturnButton;

    [Header("Client panel")]
    [SerializeField] private TMP_InputField codeInput;
    [SerializeField] private Button joinButton;
    [SerializeField] private Button clientPanelReturnButton;

    [Header("Client lobby panel")]
    [SerializeField] private TMP_Text clientPlayersText;
    [SerializeField] private Button clientLobbyReturnButton;

    [Header("Host panel")]
    [SerializeField] private TMP_Text hostCodeText;      // the TMP text that shows ONLY the code
    [SerializeField] private TMP_Text hostPlayersText;
    [SerializeField] private Button hostCopyButton;
    [SerializeField] private Button hostStartButton;
    [SerializeField] private Button hostReturnButton;

    [Header("Messages")]
    [SerializeField] private TMP_Text errorText;

    private string lastStatus = "";
    private bool isBusy;   // blocks double clicks while a network action runs

    // ---------- Setup ----------

    private void Start()
    {
        var cm = ConnectionManager.Instance;
        if (cm == null)
        {
            Debug.LogError("No ConnectionManager in the scene! Add one to a GameObject in the MainMenu scene.");
            return;
        }

        cm.StatusChanged += OnStatus;
        cm.LobbyChanged += RefreshLobby;
        cm.LeftLobby += OnLeftLobby;

        // Navigation
        playButton.onClick.AddListener(() => { ClearMessage(); Show(optionPanel); });
        exitButton.onClick.AddListener(QuitApp);
        optionReturnButton.onClick.AddListener(() => Show(mainMenuPanel));
        clientButton.onClick.AddListener(() => { ClearMessage(); Show(clientPanel); });
        clientPanelReturnButton.onClick.AddListener(() => { ClearMessage(); Show(optionPanel); });

        // Network actions
        hostButton.onClick.AddListener(OnHostClicked);
        joinButton.onClick.AddListener(OnJoinClicked);
        hostCopyButton.onClick.AddListener(OnCopyClicked);
        hostStartButton.onClick.AddListener(OnStartClicked);
        hostReturnButton.onClick.AddListener(OnLeaveClicked);
        clientLobbyReturnButton.onClick.AddListener(OnLeaveClicked);

        if (cm.CurrentSession != null)
        {
            // Back from the game with a live session. Do NOT hide the loading screen here:
            // ConnectionManager hides it when the scene load has finished for everyone.
            ShowLobby(cm.IsHost);
        }
        else
        {
            // Fresh start, or the session is gone: nothing else will hide the loading screen
            SetLoading(false, "");
            Show(mainMenuPanel);
        }
    }

    private void OnDestroy()
    {
        var cm = ConnectionManager.Instance;
        if (cm == null) return;
        cm.StatusChanged -= OnStatus;
        cm.LobbyChanged -= RefreshLobby;
        cm.LeftLobby -= OnLeftLobby;
    }

    // ---------- Button handlers ----------

    private async void OnHostClicked()
    {
        if (isBusy) return;
        isBusy = true;
        ClearMessage();
        SetLoading(true, "Creating lobby...");

        string code = null;
        try { code = await ConnectionManager.Instance.HostGameAsync(); }
        finally
        {
            SetLoading(false, "");
            isBusy = false;
        }

        if (code == null)
        {
            ShowMessage(lastStatus);   // stays on OptionPanel
            return;
        }
        ShowLobby(true);
    }

    private async void OnJoinClicked()
    {
        if (isBusy) return;

        string code = codeInput.text.Trim();
        if (string.IsNullOrEmpty(code))
        {
            ShowMessage("Enter a code first.");
            return;
        }

        isBusy = true;
        ClearMessage();
        SetLoading(true, "Connecting...");

        bool ok = false;
        try { ok = await ConnectionManager.Instance.JoinGameAsync(code); }
        finally
        {
            SetLoading(false, "");
            isBusy = false;
        }

        if (!ok)
        {
            ShowMessage(lastStatus);   // stays on ClientPanel
            return;
        }
        ShowLobby(false);
    }

    private async void OnStartClicked()
    {
        if (isBusy) return;
        isBusy = true;
        hostStartButton.interactable = false;

        bool started = false;
        try { started = await ConnectionManager.Instance.StartGameAsync(); }
        finally { isBusy = false; }

        if (!started) RefreshLobby();   // put the button back into the correct state
    }

    private async void OnLeaveClicked()
    {
        if (isBusy) return;
        isBusy = true;
        ClearMessage();
        SetLoading(true, "Leaving...");

        try { await ConnectionManager.Instance.LeaveAsync(); }   // fires LeftLobby -> OptionPanel
        finally
        {
            SetLoading(false, "");
            isBusy = false;
        }
    }

    private void OnCopyClicked()
    {
        GUIUtility.systemCopyBuffer = ConnectionManager.Instance.JoinCode ?? "";
    }

    private void QuitApp()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------- Events from ConnectionManager ----------

    private void OnLeftLobby()
    {
        codeInput.text = "";
        Show(optionPanel);
    }

    private void OnStatus(string msg)
    {
        lastStatus = msg;
        var ls = LoadingScreen.Instance;
        if (ls != null && ls.IsVisible) ls.SetText(msg);   // "Retrying (1/3)..." etc.
        else ShowMessage(msg);                             // e.g. "The lobby was closed."
    }

    // ---------- Panels ----------

    private void Show(GameObject target)
    {
        mainMenuPanel.SetActive(target == mainMenuPanel);
        optionPanel.SetActive(target == optionPanel);
        clientPanel.SetActive(target == clientPanel);
        clientLobbyPanel.SetActive(target == clientLobbyPanel);
        hostPanel.SetActive(target == hostPanel);
    }

    private void ShowLobby(bool asHost)
    {
        Show(asHost ? hostPanel : clientLobbyPanel);
        if (asHost) hostCodeText.text = ConnectionManager.Instance.JoinCode;
        RefreshLobby();
    }

    private void RefreshLobby()
    {
        var cm = ConnectionManager.Instance;
        if (cm == null || cm.CurrentSession == null) return;

        int count = cm.ConnectedPlayerCount;
        var sb = new StringBuilder();
        sb.AppendLine($"Players {count}/{cm.MaxPlayers}");
        sb.AppendLine("Player 1 (Host)");
        sb.AppendLine(count >= 2 ? "Player 2" : "Waiting for player...");
        string text = sb.ToString();

        hostPlayersText.text = text;
        clientPlayersText.text = text;
        hostStartButton.interactable = cm.CanStartGame && !isBusy;
    }

    // ---------- Loading and messages ----------

    private void SetLoading(bool on, string text)
    {
        var ls = LoadingScreen.Instance;
        if (ls == null) return;
        if (on) _ = ls.Show(text);
        else _ = ls.Hide();
    }

    private void ShowMessage(string msg)
    {
        if (errorText != null) errorText.text = msg;
    }

    private void ClearMessage() => ShowMessage("");
}