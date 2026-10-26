using UnityEngine;

public enum TerrainType { Open, Cover, Rough, Impassable }

public enum TileState { Unknown, Visible, Occupied }

[System.Serializable]
public class GridCell {
    public int x;
    public int y;
    public TileState state = TileState.Unknown; // Default is hidden/black
    public bool isOccupied => state == TileState.Occupied;
    
    public string occupyingUnitId;
    public TerrainType terrain;
    public TileView tileView; 

    public GridCell(int x, int y) {
        this.x = x;
        this.y = y;
        this.state = TileState.Unknown;
        this.terrain = TerrainType.Open;
    }
}

public class GridManager : MonoBehaviour {
    [Header("Grid Dimensions")]
    public int width = 15;  // Updated to match your 15x15 board
    public int height = 15;
    public float tileSize = 1f; // Adjust this if your tiles are spaced differently (e.g., 1m or 2m apart)

    [Header("Scene Reference")]
    [Tooltip("Drag your 'Tiles' parent GameObject from the hierarchy here.")]
    public Transform tilesParent;

    private GridCell[,] grid;

    void Awake() {
        InitializeExistingGrid();
    }

    void InitializeExistingGrid() {
        grid = new GridCell[width, height];

        // 1. Initialize logical grid coordinates
        for (int x = 0; x < width; x++) {
            for (int y = 0; y < height; y++) {
                grid[x, y] = new GridCell(x, y);
            }
        }

        // 2. Map existing scene tiles to the logical grid based on their world position
        if (tilesParent != null) {
            TileView[] existingTiles = tilesParent.GetComponentsInChildren<TileView>();
            int mappedCount = 0;

            foreach (TileView tView in existingTiles) {
                Vector2Int coord = WorldToGrid(tView.transform.position);

                if (coord.x >= 0 && coord.x < width && coord.y >= 0 && coord.y < height) {
                    grid[coord.x, coord.y].tileView = tView;
                    mappedCount++;
                } else {
                    Debug.LogWarning($"Tile at position {tView.transform.position} fell outside grid bounds ({coord.x}, {coord.y}).", tView.gameObject);
                }
            }
            Debug.Log($"Successfully mapped {mappedCount} out of {existingTiles.Length} scene tiles to the GridManager.");
        } else {
            Debug.LogError("Please assign the 'Tiles Parent' transform in the GridManager inspector!");
        }
        // Automatically trigger vision calculation after grid and tiles map successfully
        VisionManager vm = FindAnyObjectByType<VisionManager>();
        if (vm != null) vm.RecalculateVision();
    }

    public GridCell GetCell(int x, int y) {
        if (x >= 0 && x < width && y >= 0 && y < height) {
            return grid[x, y];
        }
        return null;
    }

    public Vector3 GridToWorld(int x, int y) {
        Vector3 origin = transform.position;
        return origin + new Vector3(x * tileSize, 0f, y * tileSize);
    }

    public Vector2Int WorldToGrid(Vector3 worldPosition) {
        Vector3 localPos = worldPosition - transform.position;
        int x = Mathf.RoundToInt(localPos.x / tileSize);
        int y = Mathf.RoundToInt(localPos.z / tileSize);
        return new Vector2Int(x, y);
    }
}