using UnityEngine;

public enum CardType { Building, Troop, Action }
public enum CardClass { S, A, B, C, D }   // order must match CardView.classColors
public enum SpawnZoneType { FirstTwoRowsOnly, AnyVisibleTile, NearFriendlyUnit }
public enum MobilityType { Ground, Flying, Teleporting }

[System.Flags]
public enum TargetMask { None = 0, Ground = 1, Flying = 2, Teleporting = 4 }

[CreateAssetMenu(fileName = "NewCardData", menuName = "StrategyGame/Card Data")]
public class CardData : ScriptableObject
{
    [Header("Main Card Properties")]
    public string cardName;
    public CardClass cardClass;
    public CardType cardType;
    [Min(0)] public int pointCost;

    [Header("Visuals")]
    public Sprite artwork;
    [TextArea] public string description;

    [Header("Spawn & Targeting Rules")]
    public SpawnZoneType spawnRestriction;
    public bool isAutoTargeting;
    public MobilityType mobilityType;
    public TargetMask canTarget;

    [Header("Unit Stats (If applicable)")]
    [Min(1)] public int health = 10;
    [Min(0)] public int attackDamage = 3;
    [Min(0)] public int sightRange = 3;
    [Min(0)] public int attackRange = 2;
    [Min(0)] public int movementRange = 3;
    [Min(1)] public int turnsToAttack = 1;
    [Min(1)] public int turnsToMove = 1;
    [Min(0)] public int defence = 0;

    [Header("Prefab Reference")]
    [Tooltip("The 3D low-poly unit or building prefab to spawn on the board (leave empty for instant Action cards).")]
    public GameObject spawnPrefab;

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (cardType == CardType.Action && spawnPrefab != null)
            Debug.LogWarning($"{name}: Action cards don't spawn anything, the prefab is ignored.", this);

        if (cardType != CardType.Action && spawnPrefab == null)
            Debug.LogWarning($"{name}: {cardType} card has no spawnPrefab.", this);

        if (spawnPrefab != null && spawnPrefab.GetComponent<Unity.Netcode.NetworkObject>() == null)
            Debug.LogWarning($"{name}: spawnPrefab needs a NetworkObject to be spawned over the network.", this);

        if (cardType == CardType.Building && movementRange > 0)
            Debug.LogWarning($"{name}: a Building has movementRange {movementRange}. Set it to 0 if it can't move.", this);
        if (spawnPrefab != null && spawnPrefab.GetComponent<BoardUnit>() == null)
            Debug.LogWarning($"{name}: spawnPrefab needs a BoardUnit component.", this);
    }
#endif
}