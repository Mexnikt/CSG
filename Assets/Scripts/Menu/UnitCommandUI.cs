using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class UnitCommandUI : MonoBehaviour
{
    [SerializeField] private Material arrowMaterial;   // optional; falls back to Sprites/Default
    [SerializeField] private Color arrowColor = new Color(1f, 0.9f, 0.2f);
    [SerializeField] private float arrowWidthTiles = 0.1f;
    [SerializeField] private float arcHeightTiles = 0.7f;    // peak of the arch
    [SerializeField] private float headLengthTiles = 0.35f;
    [SerializeField] private float arrowLiftTiles = 0.05f;   // lift above the tiles

    private class Arrow { public GameObject root; public LineRenderer body, head; }
    private readonly Dictionary<ulong, Arrow> arrows = new Dictionary<ulong, Arrow>();
    private readonly List<ulong> stale = new List<ulong>();
    private Material sharedMat;

    private BoardUnit selected;
    private bool hasSelection;

    private void Update()
    {
        DrawArrows();

        var board = BoardView.Instance;
        var bm = BoardManager.Instance;
        var tm = TurnManager.Instance;
        var mouse = Mouse.current;
        if (board == null || bm == null || tm == null || mouse == null) return;

        bool canEdit = GameHUD.Interactable && !GameMenuUI.IsOpen &&
                       tm.Phase.Value == TurnPhase.Planning && !tm.IsReady(GameFlow.LocalSlot);

        // if (!canEdit || (hand != null && hand.BusyWithCards)) { Deselect(); return; }
        if (hasSelection && selected == null) Deselect();   // the unit died

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        Vector2 screen = mouse.position.ReadValue();
        bool onBoard = board.ScreenToTile(screen, out int x, out int y);
        if (hasSelection) board.SetHover(onBoard ? x : -1, onBoard ? y : -1);

        var kb = Keyboard.current;
        if (hasSelection && kb != null &&
            (kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame))
            bm.RequestCancelOrder(selected.NetworkObjectId);

        bool clicked = mouse.leftButton.wasPressedThisFrame && HandUI.ClickConsumedFrame != Time.frameCount;
        if (!clicked || !onBoard) return;

        var own = OwnUnitAt(x, y);
        if (own != null)
        {
            if (hasSelection && own == selected) Deselect();
            else if (IsMovable(own)) Select(own);
        }
        else if (hasSelection)
        {
            bm.RequestOrder(selected.NetworkObjectId, x, y);
        }
    }

    // ---------- Selection ----------

    private void Select(BoardUnit u)
    {
        selected = u;
        hasSelection = true;
        BoardView.Instance.SetSelected(u.X.Value, u.Y.Value);
    }

    private void Deselect()
    {
        if (!hasSelection) return;
        hasSelection = false;
        selected = null;
        if (BoardView.Instance != null)
        {
            BoardView.Instance.SetSelected(-1, -1);
            BoardView.Instance.SetHover(-1, -1);
        }
    }

    private static BoardUnit OwnUnitAt(int x, int y)
    {
        foreach (var u in BoardUnit.All)
            if (u.Slot.Value == GameFlow.LocalSlot && u.X.Value == x && u.Y.Value == y) return u;
        return null;
    }

    private static bool IsMovable(BoardUnit u)
    {
        var cm = CardManager.Instance;
        var card = cm != null ? cm.Database.Get(u.CardId.Value) : null;
        return card != null && card.cardType != CardType.Building && card.movementRange > 0;
    }

    // ---------- Arrows ----------

    private void DrawArrows()
    {
        var bm = BoardManager.Instance;
        var board = BoardView.Instance;
        var sp = NetworkManager.Singleton != null ? NetworkManager.Singleton.SpawnManager : null;
        if (bm == null || board == null || sp == null) return;

        stale.Clear();
        foreach (var k in arrows.Keys) if (!bm.LocalOrders.ContainsKey(k)) stale.Add(k);
        foreach (var k in stale) { Destroy(arrows[k].root); arrows.Remove(k); }

        float tile = board.TileWorldSize;
        Vector3 lift = Vector3.up * (arrowLiftTiles * tile);

        foreach (var kv in bm.LocalOrders)
        {
            if (!sp.SpawnedObjects.TryGetValue(kv.Key, out var no)) continue;
            var unit = no.GetComponent<BoardUnit>();
            if (unit == null) continue;

            if (!arrows.TryGetValue(kv.Key, out var arrow)) { arrow = CreateArrow(); arrows[kv.Key] = arrow; }
            SetArrow(arrow,
                board.TileCenter(unit.X.Value, unit.Y.Value) + lift,
                board.TileCenter(kv.Value.x, kv.Value.y) + lift,
                tile);
        }
    }

    private Arrow CreateArrow()
    {
        if (sharedMat == null)
            sharedMat = arrowMaterial != null ? arrowMaterial : new Material(Shader.Find("Sprites/Default"));

        var root = new GameObject("OrderArrow");
        root.transform.SetParent(transform, false);
        return new Arrow { root = root, body = MakeLine(root.transform, "Body"), head = MakeLine(root.transform, "Head") };
    }

    private LineRenderer MakeLine(Transform parent, string lineName)
    {
        var go = new GameObject(lineName);
        go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.material = sharedMat;
        lr.startColor = lr.endColor = arrowColor;
        return lr;
    }

    private void SetArrow(Arrow arrow, Vector3 a, Vector3 b, float tile)
    {
        float dist = Vector3.Distance(a, b);
        if (dist < 0.01f * tile) { arrow.root.SetActive(false); return; }
        arrow.root.SetActive(true);

        float peak = Mathf.Min(arcHeightTiles * tile, dist * 0.4f);
        const int N = 24;
        var pts = new Vector3[N + 1];
        var cum = new float[N + 1];
        for (int i = 0; i <= N; i++)
        {
            float s = i / (float)N;
            pts[i] = Vector3.Lerp(a, b, s) + Vector3.up * (peak * 4f * s * (1f - s));   // parabola
            if (i > 0) cum[i] = cum[i - 1] + Vector3.Distance(pts[i - 1], pts[i]);
        }

        float total = cum[N];
        float head = Mathf.Min(headLengthTiles * tile, total * 0.4f);
        float neckLen = total - head;

        // First sample that lies in the arrowhead part
        int first = 1;
        while (first < N && cum[first] <= neckLen) first++;
        float f = Mathf.InverseLerp(cum[first - 1], cum[first], neckLen);
        Vector3 neck = Vector3.Lerp(pts[first - 1], pts[first], f);

        // Body: from the start to the neck, constant width
        var body = new List<Vector3>();
        for (int i = 0; i < first; i++) body.Add(pts[i]);
        body.Add(neck);
        arrow.body.positionCount = body.Count;
        arrow.body.SetPositions(body.ToArray());
        arrow.body.startWidth = arrow.body.endWidth = arrowWidthTiles * tile;

        // Head: a two-point line that tapers to a point, which makes a triangle
        arrow.head.positionCount = 2;
        arrow.head.SetPosition(0, neck);
        arrow.head.SetPosition(1, b);
        arrow.head.startWidth = arrowWidthTiles * tile * 2.6f;
        arrow.head.endWidth = 0f;
    }
}