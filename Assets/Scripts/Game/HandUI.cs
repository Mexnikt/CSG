using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class HandUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RectTransform handRect;      // pivot (0.5, 0.5), anchored bottom-center
    [SerializeField] private CardView cardPrefab;
    [SerializeField] private RectTransform deckAnchor;    // optional: where new cards fly in from

    [Header("Fan")]
    [SerializeField] private Vector2 cardSize = new Vector2(180f, 260f);
    [SerializeField] private float maxSpacing = 130f;
    [SerializeField] private float maxFanWidth = 1000f;
    [SerializeField] private float maxFanAngle = 10f;
    [SerializeField] private float arcHeight = 40f;
    [SerializeField] private bool autoSort = true;        // by cost, then name

    [Header("Hover / selection")]
    [SerializeField] private float hoverLift = 90f;
    [SerializeField] private float hoverScale = 1.3f;
    [SerializeField] private float hoverSpread = 70f;
    [SerializeField] private float selectedLift = 130f;
    [SerializeField] private float selectedScale = 1.35f;

    [Header("Drawing")]
    [SerializeField] private float drawStagger = 0.15f;

    private readonly List<CardView> views = new List<CardView>();
    private readonly List<CardView> fan = new List<CardView>();
    private readonly List<UnitPos> unitBuffer = new List<UnitPos>();
    private CardView hovered, armed;      // armed = the selected card, waiting for a tile click
    private bool orderDirty;
    private bool hooked;
    private Camera uiCam;

    public bool BusyWithCards => armed != null || hovered != null;
    public static int ClickConsumedFrame { get; private set; } = -1;    

    private void Start()
    {
        var canvas = GetComponentInParent<Canvas>().rootCanvas;
        uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
    }

    private void OnDestroy()
    {
        var cm = CardManager.Instance;
        if (cm == null || !hooked) return;
        cm.HandChanged -= OnHandChanged;
        cm.CardPlayRejected -= OnPlayRejected;
        cm.InfoChanged -= RefreshAffordability;
    }

    // The CardManager spawns after this scene's Start(), so hook up lazily
    private void TryHook()
    {
        var cm = CardManager.Instance;
        if (cm == null) return;
        cm.HandChanged += OnHandChanged;
        cm.CardPlayRejected += OnPlayRejected;
        cm.InfoChanged += RefreshAffordability;
        hooked = true;
        OnHandChanged(cm.LocalHand);
    }

    // ---------- Syncing with the server's hand ----------

    private void OnHandChanged(IReadOnlyList<HandCard> hand)
    {
        var ids = new HashSet<int>();
        foreach (var h in hand) ids.Add(h.instanceId);

        for (int i = views.Count - 1; i >= 0; i--)
        {
            if (ids.Contains(views[i].InstanceId)) continue;
            if (views[i] == armed) Disarm();
            if (views[i] == hovered) hovered = null;
            views[i].Dissolve();
            views.RemoveAt(i);
        }

        float delay = 0f;
        foreach (var h in hand)
        {
            if (views.Exists(v => v.InstanceId == h.instanceId)) continue;
            var data = CardManager.Instance.Database.Get(h.cardId);
            if (data == null) { Debug.LogError($"Unknown card id {h.cardId}"); continue; }

            var view = Instantiate(cardPrefab, handRect);
            Vector2 spawn = deckAnchor != null ? (Vector2)handRect.InverseTransformPoint(deckAnchor.position) : Vector2.zero;
            view.Init(h.instanceId, data, spawn, delay);
            delay += drawStagger;
            views.Add(view);
        }

        if (autoSort)
        {
            views.Sort((a, b) =>
            {
                int c = a.Data.pointCost.CompareTo(b.Data.pointCost);
                if (c != 0) return c;
                c = string.CompareOrdinal(a.Data.cardName, b.Data.cardName);
                return c != 0 ? c : a.InstanceId.CompareTo(b.InstanceId);
            });
        }

        orderDirty = true;
        RefreshAffordability();
    }

    private void OnPlayRejected(int instanceId)
    {
        var v = views.Find(x => x.InstanceId == instanceId);
        if (v == null) return;
        v.Pending = false;      // goes back into the fan
        v.TargetAlpha = 1f;
        orderDirty = true;
    }

    private void RefreshAffordability()
    {
        var cm = CardManager.Instance;
        if (cm == null) return;
        int points = cm.MyInfo.points;
        foreach (var v in views) v.SetAffordable(v.Data.pointCost <= points);
        if (armed != null && !armed.Affordable) Disarm();
    }

    // ---------- Input ----------

    private void Update()
    {
        if (!hooked) TryHook();

        var mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 screen = mouse.position.ReadValue();
        RectTransformUtility.ScreenPointToLocalPointInRectangle(handRect, screen, uiCam, out Vector2 local);

        if (GameMenuUI.IsOpen || !GameHUD.Interactable)
        {
            Disarm();
            if (hovered != null) { hovered = null; orderDirty = true; }
        }
        else
        {
            var newHover = PickHover(local);
            if (newHover != hovered) { hovered = newHover; orderDirty = true; }
            bool clicked = mouse.leftButton.wasPressedThisFrame;
            if (clicked && (hovered != null || armed != null)) ClickConsumedFrame = Time.frameCount;

            if (hovered != null)
            {
                ClearTileHover();
                if (clicked) ToggleArm(hovered);   // click a card: select it, click it again: cancel
            }
            else if (armed != null)
            {
                HandleBoardInput(screen, clicked);
            }
        }

        Layout();
        if (orderDirty) ApplySiblingOrder();
    }

    private void ToggleArm(CardView v)
    {
        if (v == armed) { Disarm(); return; }
        if (!v.Affordable || v.Pending) return;
        armed = v;
        orderDirty = true;
    }

    private void Disarm()
    {
        if (armed == null) return;
        armed = null;
        orderDirty = true;
        ClearTileHover();
    }

    private static void ClearTileHover()
    {
        if (BoardView.Instance != null) BoardView.Instance.SetHover(-1, -1);
    }

    private void HandleBoardInput(Vector2 screen, bool clicked)
    {
        var board = BoardView.Instance;
        var cm = CardManager.Instance;
        if (board == null || cm == null) return;

        if (!board.ScreenToTile(screen, out int x, out int y) || !CanPlaceHere(armed.Data, x, y))
        {
            board.SetHover(-1, -1);   // not a valid target: no highlight, clicks are ignored
            return;
        }

        board.SetHover(x, y);         // yellow

        if (clicked)
        {
            var v = armed;
            Disarm();
            v.Pending = true;         // waits (dimmed) for the host's answer
            v.TargetAlpha = 0.6f;
            v.TargetScale = 1f;
            orderDirty = true;
            cm.RequestPlayCardRpc(v.InstanceId, x, y);
        }
    }

    // Same rules as the host uses, so the highlight matches what will be accepted
    private bool CanPlaceHere(CardData card, int x, int y)
    {
        unitBuffer.Clear();
        foreach (var u in BoardUnit.All)
            unitBuffer.Add(new UnitPos(u.Slot.Value, u.X.Value, u.Y.Value));
        return BoardRules.CanPlace(card, GameFlow.LocalSlot, x, y, BoardView.Instance.Visible, unitBuffer);
    }

    // ---------- Hover and layout ----------

    private CardView PickHover(Vector2 p)
    {
        if (hovered != null && fan.Contains(hovered) && Inside(hovered, p, hoverLift)) return hovered;

        for (int i = fan.Count - 1; i >= 0; i--)
            if (Inside(fan[i], p, 0f)) return fan[i];
        return null;
    }

    private bool Inside(CardView v, Vector2 p, float extraUp)
    {
        Vector2 d = p - v.RestPos;
        return Mathf.Abs(d.x) <= cardSize.x * 0.5f &&
               d.y >= -cardSize.y * 0.5f && d.y <= cardSize.y * 0.5f + extraUp;
    }

    private void Layout()
    {
        fan.Clear();
        foreach (var v in views)
            if (!v.Pending) fan.Add(v);

        int n = fan.Count;
        float spacing = n > 1 ? Mathf.Min(maxSpacing, maxFanWidth / (n - 1)) : 0f;
        float mid = (n - 1) * 0.5f;

        var focus = armed != null ? armed : hovered;   // the selected card stays raised
        bool focusIsArmed = focus != null && focus == armed;
        int h = focus != null ? fan.IndexOf(focus) : -1;

        for (int i = 0; i < n; i++)
        {
            float off = i - mid;
            float t = off / Mathf.Max(mid, 3f);

            Vector2 rest = new Vector2(off * spacing, -arcHeight * t * t);
            fan[i].RestPos = rest;

            Vector2 pos = rest;
            float rot = -t * maxFanAngle;
            float scale = 1f;

            if (h >= 0)
            {
                if (i == h)
                {
                    pos.y += focusIsArmed ? selectedLift : hoverLift;
                    rot = 0f;
                    scale = focusIsArmed ? selectedScale : hoverScale;
                }
                else
                {
                    int d = i - h;
                    pos.x += Mathf.Sign(d) * hoverSpread / Mathf.Abs(d);
                }
            }

            fan[i].TargetPos = pos;
            fan[i].TargetRot = rot;
            fan[i].TargetScale = scale;
            fan[i].TargetAlpha = 1f;
        }
    }

    private void ApplySiblingOrder()
    {
        orderDirty = false;
        for (int i = 0; i < views.Count; i++) views[i].Rect.SetSiblingIndex(i);
        if (hovered != null) hovered.Rect.SetAsLastSibling();
        if (armed != null) armed.Rect.SetAsLastSibling();
    }
}