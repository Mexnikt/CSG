using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

[System.Serializable]
public class PlayerData {
    public int playerID;
    public int currentPoints = 5;
    public int maxPoints = 10;
    public List<CardData> hand = new List<CardData>();
}

public class CardManager : NetworkBehaviour {
    [Header("References")]
    public GridManager gridManager;

    [Header("Players")]
    public PlayerData playerOne = new PlayerData { playerID = 1 };
    public PlayerData playerTwo = new PlayerData { playerID = 2 };

    private CardData selectedHandCard;
    public CardData SelectedHandCard => selectedHandCard;

    private int activePlayingPlayerID = 1;

    public override void OnNetworkSpawn() {
        if (gridManager == null) {
            gridManager = FindAnyObjectByType<GridManager>();
        }
    }

    public void SetActivePlayer(int playerID) {
        activePlayingPlayerID = playerID;
    }

    PlayerData GetActivePlayerData(int playerID) {
        return playerID == 1 ? playerOne : playerTwo;
    }

    public void SelectCard(CardData card, int playerID) {
        SetActivePlayer(playerID);
        PlayerData player = GetActivePlayerData(playerID);

        if (player.currentPoints < card.pointCost) {
            Debug.LogWarning($"Player {playerID} doesn't have enough points! Costs {card.pointCost}, has {player.currentPoints}.");
            selectedHandCard = null;
            return;
        }

        selectedHandCard = card;
        Debug.Log($"Player {playerID} selected card: {card.cardName}");
    }

    public bool TryPlaySelectedCard(Vector2Int gridCoord, int playerID) {
        if (selectedHandCard == null) return false;

        PlayerData player = GetActivePlayerData(playerID);
        GridCell targetCell = gridManager.GetCell(gridCoord.x, gridCoord.y);
        if (targetCell == null) return false;

        if (!IsValidSpawnLocation(targetCell, selectedHandCard, playerID)) {
            Debug.LogWarning($"Invalid spawn location for Player {playerID}!");
            return false;
        }

        player.currentPoints -= selectedHandCard.pointCost;

        // If Netcode isn't listening or this object isn't network-spawned yet, run locally
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || !IsSpawned) {
            ExecuteCardPlayServerInternal(targetCell, selectedHandCard, playerID);
        } 
        else if (IsServer) {
            ExecuteCardPlayServerInternal(targetCell, selectedHandCard, playerID);
        } 
        else {
            // Safe to call RPC now that NetworkManager is active AND this object is spawned
            RequestPlayCardRpc(gridCoord.x, gridCoord.y, playerID);
        }

        selectedHandCard = null;
        return true;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void RequestPlayCardRpc(int x, int y, int playerID) {
        GridCell targetCell = gridManager.GetCell(x, y);
        if (targetCell != null && selectedHandCard != null) {
            ExecuteCardPlayServerInternal(targetCell, selectedHandCard, playerID);
        }
    }

    bool IsValidSpawnLocation(GridCell targetCell, CardData card, int playerID) {
        if (targetCell.state == TileState.Unknown) return false;
        if (targetCell.isOccupied && card.cardType != CardType.Action) return false;

        switch (card.spawnRestriction) {
            case SpawnZoneType.FirstTwoRowsOnly:
                bool isP1Rows = (playerID == 1 && targetCell.y <= 1);
                bool isP2Rows = (playerID == 2 && targetCell.y >= gridManager.height - 2);
                return isP1Rows || isP2Rows;

            case SpawnZoneType.AnyVisibleTile:
                return targetCell.state == TileState.Visible || targetCell.state == TileState.Occupied;

            default:
                return false;
        }
    }

   void ExecuteCardPlayServerInternal(GridCell targetCell, CardData card, int playerID) {
        Vector3 spawnWorldPos = gridManager.GridToWorld(targetCell.x, targetCell.y);

        if (card.cardType == CardType.Action) {
            Debug.Log($"Player {playerID} executed Action Card: {card.cardName}");
        } 
        else if (card.spawnPrefab != null) {
            Vector3 adjustedSpawnPos = new Vector3(spawnWorldPos.x, spawnWorldPos.y + 0.1f, spawnWorldPos.z);
            GameObject spawnedObject = Instantiate(card.spawnPrefab, adjustedSpawnPos, Quaternion.identity);
            
            // 1. Get the NetworkObject component
            NetworkObject netObj = spawnedObject.GetComponent<NetworkObject>();
            if (netObj != null) {
                // 2. Spawn on network FIRST, before writing to any NetworkVariables
                netObj.Spawn();
            }

            // 3. Now that it is spawned, safely assign grid and player values
            UnitView unitView = spawnedObject.GetComponent<UnitView>();
            if (unitView == null) unitView = spawnedObject.AddComponent<UnitView>();
            
            unitView.playerID = playerID;
            unitView.gridX = targetCell.x;
            unitView.gridY = targetCell.y;
            unitView.sourceCardData = card;

            targetCell.state = TileState.Occupied;
            targetCell.occupyingUnitId = spawnedObject.name;
            
            Debug.Log($"Player {playerID} spawned {card.cardName} at [{targetCell.x}, {targetCell.y}]");
        }
    }

    
}