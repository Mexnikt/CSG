using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class GameHUD : MonoBehaviour
{
    /// True while the HUD is fully shown. HandUI uses this to ignore the mouse while the HUD is hidden.
    public static bool Interactable { get; private set; }

    [SerializeField] private float fadeInTime = 0.5f;
    [SerializeField] private float fadeOutTime = 0.2f;
    [Tooltip("Extra wait after the loading screen is gone, before the HUD starts to appear")]
    [SerializeField] private float startDelay = 0.2f;

    private CanvasGroup group;
    private bool gameOver;
    private float clearTime;   // how long nothing has been covering the screen

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        Interactable = false;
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

    private void OnDestroy() => Interactable = false;

    private void OnGameOver(int winnerSlot, EndReason reason) => gameOver = true;
    private void OnHostLeft() => gameOver = true;

    private void Update()
    {
        bool loading = LoadingScreen.Instance != null && LoadingScreen.Instance.IsVisible;
        bool covered = loading || GameMenuUI.IsOpen || gameOver;

        clearTime = covered ? 0f : clearTime + Time.unscaledDeltaTime;
        bool show = !covered && clearTime >= startDelay;

        float target = show ? 1f : 0f;
        float time = show ? fadeInTime : fadeOutTime;
        float step = time > 0f ? Time.unscaledDeltaTime / time : 1f;
        group.alpha = Mathf.MoveTowards(group.alpha, target, step);

        Interactable = show && group.alpha > 0.9f;
        group.interactable = Interactable;
        group.blocksRaycasts = Interactable;
    }
}