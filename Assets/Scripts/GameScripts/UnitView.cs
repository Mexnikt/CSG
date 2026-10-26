using UnityEngine;
using Unity.Netcode;

public class UnitView : NetworkBehaviour {
    // Synchronize player ownership and grid coordinates across the network automatically
    public NetworkVariable<int> netPlayerID = new NetworkVariable<int>(1);
    public NetworkVariable<int> netGridX = new NetworkVariable<int>(0);
    public NetworkVariable<int> netGridY = new NetworkVariable<int>(0);

    // Backward compatibility properties for your local code
    public int playerID {
        get => netPlayerID.Value;
        set => netPlayerID.Value = value;
    }
    public int gridX {
        get => netGridX.Value;
        set => netGridX.Value = value;
    }
    public int gridY {
        get => netGridY.Value;
        set => netGridY.Value = value;
    }

    [HideInInspector]
    public CardData sourceCardData;

    public int sightRange => sourceCardData != null ? sourceCardData.sightRange : 3;

    public override void OnNetworkSpawn() {
        // Whenever the unit spawns on any client/server, update the logical grid cell state
        GridManager gridMgr = FindAnyObjectByType<GridManager>();
        if (gridMgr != null) {
            GridCell cell = gridMgr.GetCell(gridX, gridY);
            if (cell != null) {
                cell.state = TileState.Occupied;
                cell.occupyingUnitId = gameObject.name;
            }
        }
    }
}