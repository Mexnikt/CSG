using System.Collections;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LoadingScreen : MonoBehaviour
{
    public static LoadingScreen Instance { get; private set; }

    [SerializeField] private Canvas canvas; 
    [SerializeField] private CanvasGroup group;
    [SerializeField] private RectTransform spinner;
    [SerializeField] private TMP_Text messageText;   // optional
    [SerializeField] private float fadeInTime = 0.3f;
    [SerializeField] private float fadeOutTime = 0.5f;
    [SerializeField] private float spinnerSpeed = 300f;

    public bool IsVisible => group.alpha > 0.01f;

    private Coroutine fadeRoutine;
    private TaskCompletionSource<bool> pending;

    private void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);   // this object must be a ROOT object

        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        SceneManager.sceneLoaded += OnSceneLoaded;
        AssignCamera();
    }

    private void Update()
    {
        if (IsVisible && spinner != null)
            spinner.Rotate(0f, 0f, -spinnerSpeed * Time.unscaledDeltaTime);

    }


    private void OnDestroy()
    {
        if (Instance == this) SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AssignCamera();

    private void AssignCamera()
    {
        var cam = UnityEngine.Camera.main;
        if (cam == null) cam = FindAnyObjectByType<UnityEngine.Camera>();
        if (cam == null) return;

        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;   // just in front of the camera
    }

    /// Fades in. The returned task completes when the fade is finished.
    public Task Show(string message = "")
    {
        SetText(message);
        return FadeTo(1f, fadeInTime);
    }

    /// Fades out. The returned task completes when the screen is fully gone.
    public Task Hide() => FadeTo(0f, fadeOutTime);

    public void SetText(string message)
    {
        if (messageText != null) messageText.text = message;
    }

    private Task FadeTo(float target, float duration)
    {
        // Interrupt a running fade (e.g. Hide() while still fading in)
        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            pending?.TrySetResult(true);
        }
        pending = new TaskCompletionSource<bool>();
        fadeRoutine = StartCoroutine(FadeRoutine(target, duration, pending));
        return pending.Task;
    }

    private IEnumerator FadeRoutine(float target, float duration, TaskCompletionSource<bool> tcs)
    {
        if (target > 0f) group.blocksRaycasts = true;   // block clicks as soon as it starts appearing

        float start = group.alpha;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / duration));
            yield return null;
        }

        group.alpha = target;
        if (target <= 0f) group.blocksRaycasts = false; // let clicks through again
        fadeRoutine = null;
        tcs.TrySetResult(true);
    }
}