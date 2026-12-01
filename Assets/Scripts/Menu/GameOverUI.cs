using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameOverUI : MonoBehaviour
{    
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text reasonText;
    [SerializeField] private Button lobbyButton;

    private bool shown;
    private bool hostGone;

    private void Start()
    {
        panel.SetActive(false);
        lobbyButton.onClick.AddListener(OnLobbyClicked);
    }

    private void OnEnable()
    {
        GameFlow.GameOver += OnGameOver;
        if (ConnectionManager.Instance != null)
            ConnectionManager.Instance.HostLeftDuringGame += OnHostLeft;
    }

    private void OnDisable()
    {
        GameFlow.GameOver -= OnGameOver;
        if (ConnectionManager.Instance != null)
            ConnectionManager.Instance.HostLeftDuringGame -= OnHostLeft;
    }

    private void OnGameOver(int winnerSlot, EndReason reason)
    {
        bool won = winnerSlot == GameFlow.LocalSlot;
        string text = reason == EndReason.Forfeit
            ? (won ? "Your opponent left the match." : "You left the match.")
            : "Your opponent disconnected.";
        Show(won, text);
    }

    private void OnHostLeft()
    {
        hostGone = true;   // the network is gone, so the button must exit instead
        Show(true, "The host disconnected.");
    }

    private void Show(bool won, string reason)
    {
        if (shown) return;
        shown = true;
        titleText.text = won ? "VICTORY" : "DEFEAT";
        reasonText.text = reason;
        lobbyButton.interactable = true;
        panel.SetActive(true);
    }

    private async void OnLobbyClicked()
    {
        lobbyButton.interactable = false;

        if (hostGone || GameFlow.Instance == null)
        {
            // No network any more: leave the session and go back to the menu locally
            var cm = ConnectionManager.Instance;
            if (cm != null)
            {
                await cm.LeaveAsync();
                SceneManager.LoadScene(cm.MenuSceneName);
            }
            else SceneManager.LoadScene("MainMenu");
            return;
        }

        GameFlow.Instance.RequestReturnToLobby();   // host loads the lobby for everyone
    }
}