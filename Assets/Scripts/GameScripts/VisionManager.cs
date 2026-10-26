using UnityEngine;
using Unity.Netcode;

public class VisionManager : MonoBehaviour {
    [Header("References")]
    public GridManager gridManager;
    public int localPlayerID = 1; // Default fallback

    void Start() {
        if (gridManager == null) {
            gridManager = FindAnyObjectByType<GridManager>();
        }
        
        DetermineLocalPlayerID();
        RecalculateVision();
    }

    void DetermineLocalPlayerID() {
        // If Netcode is running, check our network role
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) {
            // If we are the Host (Server + Client), we are Player 1. 
            // If we are a pure Client, we are Player 2.
            if (NetworkManager.Singleton.IsServer) {
                localPlayerID = 1;
            } else {
                localPlayerID = 2;
            }
        }
    }

    public void RecalculateVision() {
        if (gridManager == null) return;
        DetermineLocalPlayerID();

        // 1. Reset board visibility relative to the local player's baseline
        for (int x = 0; x < gridManager.width; x++) {
            for (int y = 0; y < gridManager.height; y++) {
                GridCell cell = gridManager.GetCell(x, y);
                if (cell == null) continue;

                // Player 1 base is at the bottom (y <= 1), Player 2 base is at the top (y >= height - 2)
                bool isBaseVisible = (localPlayerID == 1 && cell.y <= 1) || 
                                     (localPlayerID == 2 && cell.y >= gridManager.height - 2);

                if (isBaseVisible) {
                    cell.state = cell.isOccupied ? TileState.Occupied : TileState.Visible;
                } else if (cell.state != TileState.Occupied) {
                    cell.state = TileState.Unknown; 
                }
            }
        }

        // 2. Scan all active units in the game scene
        UnitView[] activeUnits = FindObjectsByType<UnitView>(FindObjectsInactive.Exclude);
        foreach (var unit in activeUnits) {
            // Only reveal sight radiuses for units belonging to THIS local player
            if (unit.playerID == localPlayerID) {
                RevealArea(unit.gridX, unit.gridY, unit.sightRange);
            }
        }

        UpdateAllTileVisuals();
    }

    void RevealArea(int centerX, int centerY, int range) {
        for (int x = centerX - range; x <= centerX + range; x++) {
            for (int y = centerY - range; y <= centerY + range; y++) {
                GridCell cell = gridManager.GetCell(x, y);
                if (cell != null) {
                    if (cell.state == TileState.Unknown) {
                        cell.state = TileState.Visible;
                    }
                }
            }
        }
    }

    void UpdateAllTileVisuals() {
        for (int x = 0; x < gridManager.width; x++) {
            for (int y = 0; y < gridManager.height; y++) {
                GridCell cell = gridManager.GetCell(x, y);
                if (cell != null && cell.tileView != null) {
                    cell.tileView.UpdateTileStateVisual(cell.state);
                }
            }
        }
    }
}