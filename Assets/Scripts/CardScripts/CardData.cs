using UnityEngine;

public enum CardType { Building, Troop, Action }
public enum SpawnZoneType { FirstTwoRowsOnly, AnyVisibleTile, NearFriendlyUnit }

[CreateAssetMenu(fileName = "NewCardData", menuName = "StrategyGame/Card Data")]
public class CardData : ScriptableObject {
    [Header("Basic Info")]
    public string cardName;
    [TextArea] public string description;
    public Sprite cardArtwork;

    [Header("Play Requirements")]
    public CardType cardType;
    public int pointCost; // Energy / Command Points needed to play

    [Header("Spawn & Targeting Rules")]
    public SpawnZoneType spawnRestriction;
    public int rangeRequirement = 1; // E.g., distance from friendly units if applicable

    [Header("Prefab Reference")]
    [Tooltip("The 3D low-poly unit or building prefab to spawn on the board (Leave empty for instant Action cards).")]
    public GameObject spawnPrefab;

    [Header("Unit Stats (If applicable)")]
    public int maxHealth = 10;
    public int attackPower = 3;
    public int sightRange = 3; // Moved from UnitView to CardData!
}