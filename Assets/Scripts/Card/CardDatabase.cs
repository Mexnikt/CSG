using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "CardDatabase", menuName = "StrategyGame/Card Database")]
public class CardDatabase : ScriptableObject
{
    public List<CardData> cards = new();   // Never reorder or delete entries after release!

    public CardData Get(int id) => (id >= 0 && id < cards.Count) ? cards[id] : null;
    public int GetId(CardData card) => cards.IndexOf(card);

#if UNITY_EDITOR
    private void OnValidate()
    {
        var seen = new HashSet<CardData>();
        for (int i = 0; i < cards.Count; i++)
        {
            if (cards[i] == null) Debug.LogWarning($"CardDatabase: empty slot at {i}", this);
            else if (!seen.Add(cards[i])) Debug.LogWarning($"CardDatabase: duplicate {cards[i].name} at {i}", this);
        }
    }
#endif
}