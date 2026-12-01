using System.Collections.Generic;

public readonly struct UnitPos
{
    public readonly int slot, x, y;
    public UnitPos(int slot, int x, int y) { this.slot = slot; this.x = x; this.y = y; }
}

public static class BoardRules
{
    public const int Size = 15;
    public const int HomeRows = 2;
    public const int NearUnitRadius = 1;   // for SpawnZoneType.NearFriendlyUnit

    public static int Index(int x, int y) => y * Size + x;
    public static bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size;
    public static bool IsHomeRow(int slot, int y) => slot == 1 ? y < HomeRows : y >= Size - HomeRows;
    public static int Dist(int ax, int ay, int bx, int by) =>
    System.Math.Max(System.Math.Abs(ax - bx), System.Math.Abs(ay - by));   // square ("king move") distance

    /// Used by the host (authoritative) and by the client (to highlight tiles).
    public static bool CanPlace(CardData card, int slot, int x, int y, bool[] visible, IReadOnlyList<UnitPos> units)
    {
        if (card == null || !InBounds(x, y) || !visible[Index(x, y)]) return false;

        // Placeholder: action cards can target any visible tile until they get real targeting
        if (card.cardType == CardType.Action) return true;

        if (card.spawnPrefab == null) return false;
        foreach (var u in units)
            if (u.x == x && u.y == y) return false;   // occupied

        switch (card.spawnRestriction)
        {
            case SpawnZoneType.FirstTwoRowsOnly:
                return IsHomeRow(slot, y);

            case SpawnZoneType.NearFriendlyUnit:
                foreach (var u in units)
                    if (u.slot == slot &&
                        System.Math.Max(System.Math.Abs(u.x - x), System.Math.Abs(u.y - y)) <= NearUnitRadius)
                        return true;
                return false;

            default:   // AnyVisibleTile
                return true;
        }
    }
}