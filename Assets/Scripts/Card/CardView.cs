using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MPUIKIT;

[RequireComponent(typeof(CanvasGroup))]
public class CardView : MonoBehaviour
{
    [Header("Class colors (order: S, A, B, C, D)")]
    [SerializeField] private MPImage[] outlineTargets;   // MPImages whose OUTLINE takes the class color
    [SerializeField] private MPImage[] fillTargets;      // MPImages whose FILL takes the class color (optional)
    [SerializeField] private TMP_Text[] textTargets;     // texts that take the class color
    [SerializeField] private Color[] classColors =
    {
        new Color(1f, 0.8f, 0.2f),    // S gold
        new Color(0.7f, 0.4f, 0.95f), // A purple
        new Color(0.3f, 0.6f, 1f),    // B blue
        new Color(0.85f, 0.1f, 0.1f), // C red
        new Color(0.6f, 0.6f, 0.6f)   // D gray
    };
    [Header("Texts")]
    [SerializeField] private TMP_Text classAndPointsText;   // "Class & Points"
    [SerializeField] private TMP_Text nameText;             // "Name/text"
    [SerializeField] private TMP_Text healthText;           // "Health/Points"
    [SerializeField] private TMP_Text defenceText;          // "Defence/Points"
    [SerializeField] private TMP_Text attackText;           // "Attack/Points"
    [SerializeField] private TMP_Text rangeText;            // "Range/Points"

    [Header("Image")]
    [SerializeField] private Image artwork;                 // "Image"

    [Header("Frame")]
    [SerializeField] private Image cardImage;                // "Frame" (the border around the card)

    [Header("Cost color (unaffordable cards)")]
    [SerializeField] private Color unaffordableCostColor = new Color(1f, 0.3f, 0.3f);

    [Header("Motion")]
    [SerializeField] private float followSpeed = 14f;

    public int InstanceId { get; private set; }
    public CardData Data { get; private set; }
    public RectTransform Rect { get; private set; }

    // Set every frame by HandUI
    public Vector2 TargetPos;
    public float TargetRot;
    public float TargetScale = 1f;
    public float TargetAlpha = 1f;
    public Vector2 RestPos;           // fan position without hover effects (used for hit testing)

    public bool Pending;              // dropped on the play area, waiting for the server's answer
    public bool Affordable = true;
    public bool Dying { get; private set; }

    private CanvasGroup group;
    private float delay;
    private string classLetter = "";
    private string cost = "";

    private void Awake()
    {
        Rect = (RectTransform)transform;
        group = GetComponent<CanvasGroup>();
    }

    public void Init(int instanceId, CardData data, Vector2 spawnPos, float appearDelay)
    {
        InstanceId = instanceId;
        Data = data;
        ApplyClassColor(data.cardClass);
        delay = appearDelay;

        Rect.anchorMin = Rect.anchorMax = Rect.pivot = new Vector2(0.5f, 0.5f);
        Rect.anchoredPosition = spawnPos;
        Rect.localScale = Vector3.one * 0.3f;
        TargetPos = spawnPos;
        group.alpha = 0f;

        classLetter = data.cardClass.ToString();
        cost = data.pointCost.ToString();
        RefreshClassAndPoints();

        nameText.text = data.cardName;

        if (artwork != null)
        {
            artwork.sprite = data.artwork;
            artwork.enabled = data.artwork != null;
        }

        // Actions have no unit stats: show "-" (or hide the stat objects on your prefab if you prefer)
        bool isUnit = data.cardType != CardType.Action;
        SetStat(healthText, isUnit, data.health);
        SetStat(defenceText, isUnit, data.defence);
        SetStat(attackText, isUnit, data.attackDamage);
        SetStat(rangeText, isUnit, data.sightRange);   // use data.attackRange here if you want that instead

        SetAffordable(true);
    }

    private static void SetStat(TMP_Text text, bool isUnit, int value)
    {
        if (text != null) text.text = isUnit ? value.ToString() : "-";
    }

    public void SetAffordable(bool value)
    {
        Affordable = value;
        RefreshClassAndPoints();
    }

    // "C 4": only the cost number turns red when the card can't be afforded
    private void RefreshClassAndPoints()
    {
        if (classAndPointsText == null) return;
        string costPart = Affordable
            ? cost
            : $"<color=#{ColorUtility.ToHtmlStringRGB(unaffordableCostColor)}>{cost}</color>";
        classAndPointsText.text = $"{classLetter} {costPart}";
    }

    public void Dissolve()
    {
        Dying = true;
        TargetAlpha = 0f;
        TargetScale = 0.7f;
        group.blocksRaycasts = false;
        if (delay > 0f) Destroy(gameObject);
    }

    private void Update()
    {
        if (delay > 0f)
        {
            delay -= Time.unscaledDeltaTime;
            return;   // invisible until it's this card's turn to be drawn
        }

        float k = 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime);
        Rect.anchoredPosition = Vector2.Lerp(Rect.anchoredPosition, TargetPos, k);
        float z = Mathf.LerpAngle(Rect.localEulerAngles.z, TargetRot, k);
        Rect.localRotation = Quaternion.Euler(0f, 0f, z);
        Rect.localScale = Vector3.one * Mathf.Lerp(Rect.localScale.x, TargetScale, k);
        group.alpha = Mathf.Lerp(group.alpha, TargetAlpha, k);

        if (Dying && group.alpha < 0.03f) Destroy(gameObject);
    }

    private void ApplyClassColor(CardClass cardClass)
    {
        if (classColors == null || classColors.Length == 0) return;

        int i = Mathf.Clamp((int)cardClass, 0, classColors.Length - 1);
        Color c = classColors[i];

        if (outlineTargets != null)
            foreach (var img in outlineTargets)
                if (img != null) img.OutlineColor = c;

        if (fillTargets != null)
            foreach (var img in fillTargets)
                if (img != null) img.color = c;

        if (textTargets != null)
            foreach (var t in textTargets)
                if (t != null) t.color = c;
    }
}