using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using UnityEngine.InputSystem;

public class CardUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler {
    [Header("Card Ownership")]
    public int playerID = 1; // 1 for Player One, 2 for Player Two

    [Header("Card Data")]
    public CardData cardData;

    [Header("UI References")]
    public TMP_Text nameText;
    public TMP_Text costText;
    public Image artworkImage;

    private RectTransform rectTransform;
    private Canvas canvas;
    private CanvasGroup canvasGroup;
    private Vector3 originalPosition;
    private Transform originalParent;
    private CardManager cardManager;

    void Awake() {
        rectTransform = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
        
        canvas = GetComponentInParent<Canvas>();
        cardManager = FindAnyObjectByType<CardManager>();
    }

    public void Setup(CardData data, int ownerID) {
        cardData = data;
        playerID = ownerID;
        if (nameText != null) nameText.text = data.cardName;
        if (costText != null) costText.text = data.pointCost.ToString();
        if (artworkImage != null && data.cardArtwork != null) artworkImage.sprite = data.cardArtwork;
    }

    public void OnBeginDrag(PointerEventData eventData) {
        originalPosition = rectTransform.localPosition;
        originalParent = transform.parent;

        transform.SetParent(canvas.transform, true);
        canvasGroup.blocksRaycasts = false;

        if (cardManager != null) {
            cardManager.SelectCard(cardData, playerID); // <-- Passed playerID here
        }
    }

    public void OnDrag(PointerEventData eventData) {
        rectTransform.anchoredPosition += eventData.delta / canvas.scaleFactor;
    }

    public void OnEndDrag(PointerEventData eventData) {
        transform.SetParent(originalParent, true);
        rectTransform.localPosition = originalPosition;
        canvasGroup.blocksRaycasts = true;

        TryDropCardOnBoard();
    }

    void TryDropCardOnBoard() {
        Camera mainCam = Camera.main;
        if (mainCam == null || Mouse.current == null) return;

        Vector2 mouseScreenPosition = Mouse.current.position.ReadValue();
        Ray ray = mainCam.ScreenPointToRay(mouseScreenPosition);
        RaycastHit hit;
        
        LayerMask boardLayer = LayerMask.GetMask("Board"); 

        if (Physics.Raycast(ray, out hit, 100f, boardLayer)) {
            GridManager gridMgr = FindAnyObjectByType<GridManager>();
            if (gridMgr != null) {
                Vector2Int gridCoord = gridMgr.WorldToGrid(hit.point);
                if (cardManager != null) {
                    bool success = cardManager.TryPlaySelectedCard(gridCoord, playerID); // <-- Passed playerID here
                    if (success) {
                        Destroy(gameObject);

                        VisionManager visionMgr = FindAnyObjectByType<VisionManager>();
                        if (visionMgr != null) visionMgr.RecalculateVision();
                    }
                }
            }
        }
    }
}