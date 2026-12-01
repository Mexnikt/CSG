using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameMenuUI : MonoBehaviour
{
    /// Other scripts (e.g. the camera) can check this to ignore input while the menu is open.
    public static bool IsOpen { get; private set; }

    [Header("CRT Volume")]
    [SerializeField] private GameObject crtVolume;

    [Header("Canvas")]
    [SerializeField] private Canvas gameMenu;


    [Header("Game menu buttons")]
    [SerializeField] private Button returnToLobbyButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button continueButton;

    private bool locked;   // true once the game is over

    private void OnEnable()  => GameFlow.GameOver += OnGameOver;
    private void OnDisable() => GameFlow.GameOver -= OnGameOver;

    private void Start()
    {
        continueButton.onClick.AddListener(() => SetOpen(false));
        returnToLobbyButton.onClick.AddListener(OnReturnToLobbyClicked);
        settingsButton.onClick.AddListener(() => Debug.Log("Settings: not implemented yet"));

        SetOpen(false);
    }

    private void OnDestroy() => IsOpen = false;

    private void Update()
    {
        if (locked) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            SetOpen(!IsOpen);
    }

    private void OnGameOver(int winnerSlot, EndReason reason)
    {
        locked = true;
        SetOpen(false, keepCrt: true);   
    }

    private void SetOpen(bool open, bool keepCrt = false)
    {
         IsOpen = open;
        gameMenu.enabled = open;
        if (crtVolume != null && !keepCrt)
            crtVolume.SetActive(open);
        if (open) returnToLobbyButton.interactable = true;
    }

    private void OnReturnToLobbyClicked()
    {
        returnToLobbyButton.interactable = false;   // no double clicks

        if (GameFlow.Instance != null)
            GameFlow.Instance.RequestForfeit();     // leaving a running match = forfeit
        else
            SceneManager.LoadScene("MainMenu");     // offline test in the Game scene
    }
}