using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class DeckEntry
{
    public CardData card;
    [Min(1)] public int count = 1;
}

[CreateAssetMenu(fileName = "NewDeck", menuName = "StrategyGame/Deck")]
public class DeckData : ScriptableObject
{
    public string deckName;
    public List<DeckEntry> entries = new();

    public int TotalCards
    {
        get { int n = 0; foreach (var e in entries) if (e.card != null) n += e.count; return n; }
    }
}