using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class CardManager : NetworkBehaviour
{
    public static CardManager Instance { get; private set; }
    

    [Header("Data")]
    [SerializeField] private CardDatabase database;
    [SerializeField] private DeckData defaultDeck;   // both players use this until deck selection exists

    [Header("Rules")]
    [SerializeField] private int expectedPlayers = 2;
    [SerializeField] private int startingHandSize = 5;
    [SerializeField] private int maxHandSize = 7;
    [SerializeField] private int startingPoints = 5;
    [SerializeField] private float dealDelay = 1f;   // lets the loading screen fade out first

    public CardDatabase Database => database;

    // ---------- Public info (everyone) ----------
    private readonly NetworkVariable<PublicInfo> info1 = new NetworkVariable<PublicInfo>();
    private readonly NetworkVariable<PublicInfo> info2 = new NetworkVariable<PublicInfo>();

    public PublicInfo GetInfo(int slot) => (slot == 1 ? info1 : info2).Value;
    public PublicInfo MyInfo => GetInfo(GameFlow.LocalSlot);
    public PublicInfo OpponentInfo => GetInfo(GameFlow.LocalSlot == 1 ? 2 : 1);

    // ---------- Local hand (this machine's player only) ----------
    public IReadOnlyList<HandCard> LocalHand => localHand;
    private readonly List<HandCard> localHand = new List<HandCard>();

    public event Action<IReadOnlyList<HandCard>> HandChanged;
    public event Action<int> CardPlayRejected;   // instanceId
    public event Action InfoChanged;

    // ---------- Server only ----------
    /// Raised on the server when a play was accepted: (slot, card, world point). The board will use this.
    public event Action<int, CardData, int, int> CardPlayed;

    /// The turn system sets this: orders/cards may only be played during planning.
    public bool PlanningOpen { get; set; } = false;      // the TurnManager opens it (was: true)
    public bool DealComplete { get; private set; }

    private class PlayerState
    {
        public ulong clientId;
        public int slot;
        public int points;
        public readonly List<int> drawPile = new List<int>();   // instance ids
        public readonly List<int> discard = new List<int>();
        public readonly List<HandCard> hand = new List<HandCard>();
        public readonly Dictionary<int, int> cardOf = new Dictionary<int, int>();   // instance -> card id
    }

    private readonly Dictionary<ulong, PlayerState> players = new Dictionary<ulong, PlayerState>();
    private readonly HashSet<ulong> readyClients = new HashSet<ulong>();
    private readonly System.Random rng = new System.Random();
    private int nextInstanceId = 1;
    private bool dealt;

    // ---------- Lifecycle ----------

    public override void OnNetworkSpawn()
    {
        Instance = this;
        info1.OnValueChanged += OnInfoChanged;
        info2.OnValueChanged += OnInfoChanged;

        // Tell the server this machine has loaded the scene, so it can safely send our hand
        ClientReadyRpc();
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
        info1.OnValueChanged -= OnInfoChanged;
        info2.OnValueChanged -= OnInfoChanged;
    }

    private void OnInfoChanged(PublicInfo a, PublicInfo b) => InfoChanged?.Invoke();

    // ---------- Client -> server ----------

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ClientReadyRpc(RpcParams rpcParams = default)
    {
        if (dealt) return;
        readyClients.Add(rpcParams.Receive.SenderClientId);
        if (readyClients.Count >= expectedPlayers) StartCoroutine(DealRoutine());
    }

    /// Called by the local player's hand UI when a card is dropped on the play area.
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestPlayCardRpc(int instanceId, int tileX, int tileY, RpcParams rpcParams = default)
    {
        ulong sender = rpcParams.Receive.SenderClientId;
        if (!players.TryGetValue(sender, out var p) || !TryPlay(p, instanceId, tileX, tileY))
            PlayRejectedRpc(instanceId, RpcTarget.Single(sender, RpcTargetUse.Temp));
    }

    // ---------- Server -> one client ----------

    [Rpc(SendTo.SpecifiedInParams)]
    private void SetHandRpc(HandCard[] hand, RpcParams rpcParams)
    {
        localHand.Clear();
        localHand.AddRange(hand);
        HandChanged?.Invoke(localHand);
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void PlayRejectedRpc(int instanceId, RpcParams rpcParams)
    {
        CardPlayRejected?.Invoke(instanceId);
    }

    // ---------- Server logic ----------

    private IEnumerator DealRoutine()
    {
        dealt = true;
        yield return new WaitForSeconds(dealDelay);

        foreach (var id in NetworkManager.ConnectedClientsIds)
        {
            var p = new PlayerState
            {
                clientId = id,
                slot = id == NetworkManager.ServerClientId ? 1 : 2,
                points = startingPoints
            };
            BuildDeck(p);
            Draw(p, startingHandSize);
            players[id] = p;
            if (BoardManager.Instance != null) BoardManager.Instance.ServerRegisterPlayer(p.slot, id);
        }

        foreach (var p in players.Values) { PushHand(p); PushInfo(p); }
        if (BoardManager.Instance != null) BoardManager.Instance.ServerRefreshAll();
        DealComplete = true;
    }

    private void BuildDeck(PlayerState p)
    {
        foreach (var entry in defaultDeck.entries)
        {
            int cardId = database.GetId(entry.card);
            if (cardId < 0)
            {
                Debug.LogError($"Card {entry.card?.name} is not in the CardDatabase!");
                continue;
            }
            for (int i = 0; i < entry.count; i++)
            {
                int inst = nextInstanceId++;
                p.cardOf[inst] = cardId;
                p.drawPile.Add(inst);
            }
        }
        Shuffle(p.drawPile);
    }

    private void Draw(PlayerState p, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (p.hand.Count >= maxHandSize) break;

            if (p.drawPile.Count == 0)
            {
                if (p.discard.Count == 0) break;
                p.drawPile.AddRange(p.discard);   // reshuffle the discard pile
                p.discard.Clear();
                Shuffle(p.drawPile);
            }

            int inst = p.drawPile[p.drawPile.Count - 1];
            p.drawPile.RemoveAt(p.drawPile.Count - 1);
            p.hand.Add(new HandCard { instanceId = inst, cardId = p.cardOf[inst] });
        }
    }

   private bool TryPlay(PlayerState p, int instanceId, int tileX, int tileY)
    {
        if (!PlanningOpen) return false;
        if (GameFlow.Instance != null && GameFlow.Instance.IsGameOver) return false;

        int idx = p.hand.FindIndex(h => h.instanceId == instanceId);
        if (idx < 0) return false;

        var card = database.Get(p.hand[idx].cardId);
        if (card == null || card.pointCost > p.points) return false;

        var board = BoardManager.Instance;
        if (board == null || !board.CanPlace(p.slot, card, tileX, tileY)) return false;

        p.points -= card.pointCost;
        p.hand.RemoveAt(idx);
        if (card.cardType == CardType.Action) p.discard.Add(instanceId);

        PushHand(p);
        PushInfo(p);
        board.PlaceCard(p.slot, card, tileX, tileY);
        CardPlayed?.Invoke(p.slot, card, tileX, tileY);
        return true;

    }

    private void PushHand(PlayerState p) =>
        SetHandRpc(p.hand.ToArray(), RpcTarget.Single(p.clientId, RpcTargetUse.Temp));

    private void PushInfo(PlayerState p)
    {
        var v = new PublicInfo
        {
            handCount = p.hand.Count,
            deckCount = p.drawPile.Count,
            discardCount = p.discard.Count,
            points = p.points
        };
        if (p.slot == 1) info1.Value = v; else info2.Value = v;
    }

    private void Shuffle(List<int> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    // ---------- Server API for the future turn system ----------

    private PlayerState BySlot(int slot)
    {
        foreach (var p in players.Values) if (p.slot == slot) return p;
        return null;
    }

    public void ServerDraw(int slot, int count)
    {
        if (!IsServer) return;
        var p = BySlot(slot);
        if (p == null) return;
        Draw(p, count);
        PushHand(p);
        PushInfo(p);
    }

    public void ServerAddPoints(int slot, int amount)
    {
        if (!IsServer) return;
        var p = BySlot(slot);
        if (p == null) return;
        p.points += amount;
        PushInfo(p);
    }
}