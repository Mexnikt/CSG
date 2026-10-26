using UnityEngine;
using Unity.Netcode;
using UnityEngine.UI;

public class LobbyController : MonoBehaviour {
    [Header("UI Buttons")]
    public Button hostButton;
    public Button clientButton;

    void Start() {
        if (hostButton != null) {
            hostButton.onClick.AddListener(StartHostGame);
        }
        if (clientButton != null) {
            clientButton.onClick.AddListener(StartClientGame);
        }
    }

    public void StartHostGame() {
        // Starts the game as the Host (Server + Player 1)
        if (NetworkManager.Singleton != null) {
            NetworkManager.Singleton.StartHost();
            Debug.Log("NetworkManager: Started Host.");
            HideLobbyButtons();
        }
    }

    public void StartClientGame() {
        // Starts the game as a Client (Player 2)
        if (NetworkManager.Singleton != null) {
            NetworkManager.Singleton.StartClient();
            Debug.Log("NetworkManager: Started Client.");
            HideLobbyButtons();
        }
    }

    void HideLobbyButtons() {
        // Hide buttons once connected so players can see the board
        if (hostButton != null) hostButton.gameObject.SetActive(false);
        if (clientButton != null) clientButton.gameObject.SetActive(false);
    }
}