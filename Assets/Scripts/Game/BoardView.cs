using System;
using UnityEngine;

public class BoardView : MonoBehaviour
{
    public static BoardView Instance { get; private set; }

    [Header("Board")]
    [Tooltip("Parent object whose DIRECT children are the 225 tiles")]
    [SerializeField] private Transform tilesRoot;
    [Tooltip("Distance between tile centers (in tilesRoot local units)")]
    [SerializeField] private float tileSize = 1f;
    [Tooltip("Height of the tile surface above tilesRoot (where units stand)")]
    [SerializeField] private float surfaceHeight = 0f;

    [Header("Colors")]
    [SerializeField] private Color unknownColor = Color.black;
    [SerializeField] private Color visibleColor = Color.white;
    [SerializeField] private Color selectedColor = Color.yellow;
    [SerializeField] private Color selectedUnitColor = new Color(1f, 0.6f, 0f);


    public event Action VisibilityChanged;
    public bool[] Visible => visible;
    public bool IsVisible(int x, int y) => BoardRules.InBounds(x, y) && visible[BoardRules.Index(x, y)];
    /// Size of one tile in world units (accounts for the board's scale)
    public float TileWorldSize => tileSize * Mathf.Abs(tilesRoot != null ? tilesRoot.lossyScale.x : 1f);

    private readonly Renderer[] renderers = new Renderer[BoardRules.Size * BoardRules.Size];
    private readonly bool[] visible = new bool[BoardRules.Size * BoardRules.Size];
    private int hoverX = -1, hoverY = -1;
    private int selX = -1, selY = -1;
    private MaterialPropertyBlock block;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");   // URP
    private static readonly int ColorId = Shader.PropertyToID("_Color");           // built-in

    private void Awake()
    {
        Instance = this;
        block = new MaterialPropertyBlock();
        if (tilesRoot == null) tilesRoot = transform;
        MapTiles();
        RepaintAll();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Coordinates come from each tile's position, so the child order doesn't matter
    private void MapTiles()
    {
        float half = (BoardRules.Size - 1) * 0.5f;
        int found = 0;

        foreach (Transform t in tilesRoot)
        {
            var r = t.GetComponentInChildren<Renderer>();
            if (r == null) continue;

            Vector3 l = tilesRoot.InverseTransformPoint(t.position);
            int x = Mathf.RoundToInt(l.x / tileSize + half);
            int y = Mathf.RoundToInt(l.z / tileSize + half);

            if (!BoardRules.InBounds(x, y)) { Debug.LogWarning($"Tile {t.name} maps outside the grid ({x},{y}). Check tileSize.", t); continue; }
            int i = BoardRules.Index(x, y);
            if (renderers[i] != null) { Debug.LogWarning($"Tile {t.name} maps to the same cell ({x},{y}) as another tile. Check tileSize.", t); continue; }

            renderers[i] = r;
            found++;
        }

        if (found != renderers.Length)
            Debug.LogWarning($"BoardView mapped {found} of {renderers.Length} tiles. Check tilesRoot and tileSize.", this);
    }

    // ---------- Coordinates ----------

    public Vector3 TileCenter(int x, int y)
    {
        float half = (BoardRules.Size - 1) * 0.5f;
        return tilesRoot.TransformPoint(new Vector3((x - half) * tileSize, surfaceHeight, (y - half) * tileSize));
    }

    public bool ScreenToTile(Vector2 screen, out int x, out int y)
    {
        x = y = -1;
        var cam = UnityEngine.Camera.main;
        if (cam == null) return false;

        var plane = new Plane(tilesRoot.up, tilesRoot.TransformPoint(new Vector3(0f, surfaceHeight, 0f)));
        Ray ray = cam.ScreenPointToRay(screen);
        if (!plane.Raycast(ray, out float d)) return false;

        Vector3 l = tilesRoot.InverseTransformPoint(ray.GetPoint(d));
        float half = (BoardRules.Size - 1) * 0.5f;
        x = Mathf.RoundToInt(l.x / tileSize + half);
        y = Mathf.RoundToInt(l.z / tileSize + half);
        return BoardRules.InBounds(x, y);
    }

    // ---------- State ----------

    public void ApplyVisibility(bool[] newVisible)
    {
        Array.Copy(newVisible, visible, Mathf.Min(newVisible.Length, visible.Length));
        RepaintAll();
        VisibilityChanged?.Invoke();
    }

    public void SetHover(int x, int y)
    {
        if (x == hoverX && y == hoverY) return;
        int ox = hoverX, oy = hoverY;
        hoverX = x; hoverY = y;
        if (BoardRules.InBounds(ox, oy)) Paint(ox, oy);
        if (BoardRules.InBounds(x, y)) Paint(x, y);
    }
    public void SetSelected(int x, int y)
    {
        if (x == selX && y == selY) return;
        int ox = selX, oy = selY;
        selX = x; selY = y;
        if (BoardRules.InBounds(ox, oy)) Paint(ox, oy);
        if (BoardRules.InBounds(x, y)) Paint(x, y);
    }

    // ---------- Painting ----------

    private void RepaintAll()
    {
        for (int y = 0; y < BoardRules.Size; y++)
            for (int x = 0; x < BoardRules.Size; x++)
                Paint(x, y);
    }

    private void Paint(int x, int y)
    {
        int i = BoardRules.Index(x, y);
        var r = renderers[i];
        if (r == null) return;

        Color c = (x == selX && y == selY) ? selectedUnitColor
        : (x == hoverX && y == hoverY) ? selectedColor
        : (visible[i] ? visibleColor : unknownColor);
        r.GetPropertyBlock(block);
        block.SetColor(BaseColorId, c);
        block.SetColor(ColorId, c);
        r.SetPropertyBlock(block);
    }
}