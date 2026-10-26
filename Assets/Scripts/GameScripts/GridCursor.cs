using UnityEngine;
using UnityEngine.InputSystem;

public class GridCursor : MonoBehaviour {
    [Header("References")]
    public GridManager gridManager; 
    public CardManager cardManager;
    
    [Header("Highlight Settings")]
    public Color hoverColor = Color.yellow;
    public float emissionIntensity = 2.5f;

    [Header("Layer Mask")]
    public LayerMask boardLayerMask;

    private Camera mainCamera;
    private Vector2Int currentHoveredCell = new Vector2Int(-1, -1);
    private TileView lastHoveredTile = null;

    void Start() {
        mainCamera = Camera.main;
        if (gridManager == null) {
            gridManager = FindAnyObjectByType<GridManager>();
        }
    }

    void Update() {
        if (Mouse.current == null || mainCamera == null || gridManager == null) return;

        UpdateCursorRaycast();
        HandleCellClick();
    }

    void UpdateCursorRaycast() {
        Vector2 mouseScreenPosition = Mouse.current.position.ReadValue();
        Ray ray = mainCamera.ScreenPointToRay(mouseScreenPosition);

        RaycastHit hit;
        bool hasHit = Physics.Raycast(ray, out hit, 100f, boardLayerMask);

        if (hasHit) {
            Vector2Int gridCoord = gridManager.WorldToGrid(hit.point);

            if (IsValidCell(gridCoord)) {
                if (currentHoveredCell != gridCoord) {
                    // Turn off highlight on previous tile
                    if (lastHoveredTile != null) {
                        lastHoveredTile.SetHighlight(false, hoverColor, emissionIntensity);
                    }

                    // Get new cell and highlight its tile
                    currentHoveredCell = gridCoord;
                    GridCell cell = gridManager.GetCell(gridCoord.x, gridCoord.y);
                    if (cell != null && cell.tileView != null) {
                        lastHoveredTile = cell.tileView;
                        lastHoveredTile.SetHighlight(true, hoverColor, emissionIntensity);
                    }
                }
                return;
            }
        }

        // If mouse moves off the board entirely, clear the highlight
        ClearHighlight();
    }

    void ClearHighlight() {
        if (lastHoveredTile != null) {
            lastHoveredTile.SetHighlight(false, hoverColor, emissionIntensity);
            lastHoveredTile = null;
        }
        currentHoveredCell = new Vector2Int(-1, -1);
    }

    void HandleCellClick() {
    if (Mouse.current.leftButton.wasPressedThisFrame) {
        if (currentHoveredCell.x != -1 && currentHoveredCell.y != -1) {
            
            // If a card is selected in hand, try to play it
            if (cardManager != null && cardManager.SelectedHandCard != null) {
                bool playedSuccessfully = cardManager.TryPlaySelectedCard(currentHoveredCell, 1);
                if (playedSuccessfully) {
                    return; // Card played, skip normal tile selection
                }
            }

            // Otherwise, normal unit selection or cell inspection logic goes here
            Debug.Log($"Inspected Grid Cell: X = {currentHoveredCell.x}, Y = {currentHoveredCell.y}");
        }
    }
}

    bool IsValidCell(Vector2Int coord) {
        return coord.x >= 0 && coord.x < gridManager.width && 
               coord.y >= 0 && coord.y < gridManager.height;
    }
}