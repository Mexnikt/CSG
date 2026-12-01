using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class BoardManager : NetworkBehaviour
{
    public static BoardManager Instance { get; private set; }

    [Header("Rules")]
    [SerializeField] private bool persistOrders = true;   // false: orders last one turn only
    [SerializeField] private bool logMovement = false;

    [Header("Timing")]
    [SerializeField] private float secondsPerStep = 0.5f;   // how long one tile of movement takes visually
    private const ulong None = ulong.MaxValue;

    private class ServerUnit
    {
        public NetworkObject no;
        public BoardUnit view;
        public CardData card;
        public int slot, x, y, hp;
        public int moveTimer, attackTimer;
        public bool hasOrder;
        public Vector2Int order;
        public ulong target = None;
        public ulong Id => no.NetworkObjectId;
    }

    private class Hit
    {
        public ServerUnit a, t;
        public int dmg, ax, ay, tx, ty;
        public ulong aid, tid;
    }

    private readonly List<ServerUnit> units = new List<ServerUnit>();
    private readonly bool[][] visible =
    {
        new bool[BoardRules.Size * BoardRules.Size],
        new bool[BoardRules.Size * BoardRules.Size]
    };
    private readonly Dictionary<int, ulong> clientOfSlot = new Dictionary<int, ulong>();
    private readonly List<UnitPos> posBuffer = new List<UnitPos>();

    // Client side: this player's confirmed orders (unit id -> target tile)
    private readonly Dictionary<ulong, Vector2Int> localOrders = new Dictionary<ulong, Vector2Int>();
    public IReadOnlyDictionary<ulong, Vector2Int> LocalOrders => localOrders;
    public event System.Action OrdersChanged;

    public override void OnNetworkSpawn() => Instance = this;

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
    }

    // ======================= Client API =======================

    public void RequestOrder(ulong unitId, int x, int y) => SetOrderRpc(unitId, x, y);
    public void RequestCancelOrder(ulong unitId) => CancelOrderRpc(unitId);

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void SetOrderRpc(ulong unitId, int x, int y, RpcParams rpcParams = default)
    {
        int slot = SlotOf(rpcParams.Receive.SenderClientId);
        var u = Find(unitId);
        if (CanEditOrders(slot) && u != null && u.slot == slot && CanMove(u.card) &&
            BoardRules.InBounds(x, y) && !(x == u.x && y == u.y))
        {
            var path = FindPath(u, new Vector2Int(x, y));
            if (path != null && path.Count > 0)
            {
                u.hasOrder = true;
                u.order = path[path.Count - 1];   // the farthest tile reachable this turn
            }
        }
        PushOrders(slot);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void CancelOrderRpc(ulong unitId, RpcParams rpcParams = default)
    {
        int slot = SlotOf(rpcParams.Receive.SenderClientId);
        var u = Find(unitId);
        if (CanEditOrders(slot) && u != null && u.slot == slot) u.hasOrder = false;
        PushOrders(slot);
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void SetOrdersRpc(ulong[] ids, int[] xs, int[] ys, RpcParams rpcParams)
    {
        localOrders.Clear();
        for (int i = 0; i < ids.Length; i++) localOrders[ids[i]] = new Vector2Int(xs[i], ys[i]);
        OrdersChanged?.Invoke();
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void CombatFxRpc(ulong aid, ulong tid, int ax, int ay, int tx, int ty,
                            int dmg, int tslot, float delay, RpcParams rpcParams)
    {
        BoardUnit.PlayCombatFx(aid, tid, ax, ay, tx, ty, dmg, tslot, delay);
    }

    // ======================= Server API =======================

    public void ServerRegisterPlayer(int slot, ulong clientId) => clientOfSlot[slot] = clientId;

    public bool CanPlace(int slot, CardData card, int x, int y)
    {
        if (!IsServer) return false;
        FillPositions();
        return BoardRules.CanPlace(card, slot, x, y, visible[slot - 1], posBuffer);
    }

    public void PlaceCard(int slot, CardData card, int x, int y)
    {
        if (!IsServer || card.cardType == CardType.Action) return;

        var go = Instantiate(card.spawnPrefab, BoardView.Instance.TileCenter(x, y),
                             Quaternion.Euler(0f, slot == 1 ? 0f : 180f, 0f));
        var no = go.GetComponent<NetworkObject>();
        var view = go.GetComponent<BoardUnit>();
        if (no == null || view == null)
        {
            Debug.LogError($"{card.name}: spawnPrefab needs NetworkObject and BoardUnit.", card);
            Destroy(go);
            return;
        }

        no.SpawnWithObservers = false;
        no.Spawn();
        view.Slot.Value = slot;
        view.X.Value = x;
        view.Y.Value = y;
        view.MaxHealth.Value = card.health;
        view.Health.Value = card.health;
        view.CardId.Value = CardManager.Instance.Database.GetId(card);
        view.PlacedAt.Value = NetworkManager.ServerTime.Time;

        units.Add(new ServerUnit { no = no, view = view, card = card, slot = slot, x = x, y = y, hp = card.health });
        view.PlaySpawn();        // the host's own view of the animation (skipped if the host can't see the tile)
        ServerRefreshAll();
    }

    public void ServerRefreshAll()
    {
        for (int slot = 1; slot <= 2; slot++)
        {
            Recompute(slot);
            UpdateObservers(slot);
            Push(slot);
        }
    }

    // ======================= Turn resolution =======================

   public void ServerResolveTurn()
    {
        if (!IsServer) return;

        var moved = new HashSet<ServerUnit>();
        int maxSteps = ResolveMovement(moved);

        Recompute(1);
        Recompute(2);
        var hits = ResolveCombat(moved);

        // Attacks start when the movement is over. Health and deaths are applied when the hits land.
        float combatDelay = Mathf.Min(maxSteps * secondsPerStep, 2f);

        var snapshot = new List<(BoardUnit view, int hp)>();
        foreach (var u in units) snapshot.Add((u.view, Mathf.Max(0, u.hp)));
        var dead = units.FindAll(u => u.hp <= 0);
        foreach (var d in dead) units.Remove(d);

        StartCoroutine(ApplyResults(snapshot, dead, combatDelay + BoardUnit.HitDelay));

        ServerRefreshAll();
        PushOrders(1);
        PushOrders(2);
        SendCombatFx(hits, combatDelay);
    }

    private IEnumerator ApplyResults(List<(BoardUnit view, int hp)> snapshot, List<ServerUnit> dead, float delay)
    {
        yield return new WaitForSeconds(delay);

        foreach (var (view, hp) in snapshot)
            if (view != null && view.IsSpawned) view.Health.Value = hp;   // clients play hit and death from this

        if (dead.Count == 0) yield break;
        yield return new WaitForSeconds(BoardUnit.DeathTime + 0.15f);
        foreach (var d in dead)
            if (d.no != null && d.no.IsSpawned) d.no.Despawn();
    }

    private int ResolveMovement(HashSet<ServerUnit> moved)
    {
        var plans = new Dictionary<ServerUnit, List<Vector2Int>>();

        foreach (var u in units)
        {
            if (u.moveTimer > 0) { u.moveTimer--; continue; }
            if (!u.hasOrder) continue;

            var path = FindPath(u, u.order);
            if (path == null || path.Count == 0 || (path.Count == 1 && UnitAt(u.order.x, u.order.y) != null))
            {
                u.hasOrder = false;
                continue;
            }
            plans[u] = path;
        }

        int maxSteps = 0;
        foreach (var p in plans.Values) maxSteps = Mathf.Max(maxSteps, p.Count);

        var stepsTaken = new Dictionary<ServerUnit, int>();

        for (int step = 0; step < maxSteps; step++)
        {
            var cand = new Dictionary<ServerUnit, Vector2Int>();
            foreach (var kv in plans)
                // hard limit: never more steps than movementRange
                if (step < kv.Value.Count && step < kv.Key.card.movementRange)
                    cand[kv.Key] = kv.Value[step];

            bool changed = true;
            while (changed)
            {
                changed = false;
                var claims = new Dictionary<Vector2Int, int>();
                foreach (var t in cand.Values) claims[t] = claims.TryGetValue(t, out int n) ? n + 1 : 1;

                foreach (var u in new List<ServerUnit>(cand.Keys))
                {
                    Vector2Int t = cand[u];
                    bool blocked = claims[t] > 1;

                    var occ = UnitAt(t.x, t.y);
                    if (!blocked && occ != null && occ != u)
                    {
                        if (!cand.TryGetValue(occ, out var occTarget)) blocked = true;
                        else if (occTarget.x == u.x && occTarget.y == u.y) blocked = true;
                    }

                    if (blocked)
                    {
                        cand.Remove(u);
                        plans.Remove(u);
                        changed = true;
                    }
                }
            }

            foreach (var kv in cand)
            {
                kv.Key.x = kv.Value.x;
                kv.Key.y = kv.Value.y;
                moved.Add(kv.Key);
                stepsTaken[kv.Key] = step + 1;
            }
        }

        foreach (var u in moved)
        {
            u.view.X.Value = u.x;
            u.view.Y.Value = u.y;
            u.moveTimer = Mathf.Max(0, u.card.turnsToMove - 1);
            if (u.hasOrder && u.x == u.order.x && u.y == u.order.y) u.hasOrder = false;
        }

        if (!persistOrders)
            foreach (var u in units) u.hasOrder = false;

        if (logMovement)
            foreach (var kv in stepsTaken)
                Debug.Log($"[Move] {kv.Key.card.cardName} moved {kv.Value}/{kv.Key.card.movementRange} steps");

        return maxSteps;
    }

    private List<Hit> ResolveCombat(HashSet<ServerUnit> moved)
    {
        var hits = new List<Hit>();

        foreach (var u in units)
        {
            if (moved.Contains(u)) { u.target = None; continue; }   // moving units only discover
            if (u.attackTimer > 0) { u.attackTimer--; continue; }   // still recharging
            if (!u.card.isAutoTargeting || u.card.attackDamage <= 0) continue;

            var t = ChooseTarget(u);
            if (t == null) { u.target = None; continue; }

            u.target = t.Id;
            u.attackTimer = Mathf.Max(0, u.card.turnsToAttack - 1);
            hits.Add(new Hit
            {
                a = u, t = t, aid = u.Id, tid = t.Id,
                ax = u.x, ay = u.y, tx = t.x, ty = t.y,
                dmg = Mathf.Max(1, u.card.attackDamage - t.card.defence)
            });
        }

        // Damage is applied only after every attack was decided: stationary units hit each other
        foreach (var h in hits) h.t.hp -= h.dmg;
        return hits;
    }

    private ServerUnit ChooseTarget(ServerUnit u)
    {
        var vis = visible[u.slot - 1];

        bool Valid(ServerUnit e) =>
            e.slot != u.slot &&
            BoardRules.Dist(u.x, u.y, e.x, e.y) <= u.card.attackRange &&
            vis[BoardRules.Index(e.x, e.y)] &&
            CanTarget(u.card, e.card);

        // Keep the first enemy while it is still a valid target
        if (u.target != None)
        {
            var cur = Find(u.target);
            if (cur != null && Valid(cur)) return cur;
        }

        ServerUnit best = null;
        int bestDist = int.MaxValue;
        foreach (var e in units)
        {
            if (!Valid(e)) continue;
            int d = BoardRules.Dist(u.x, u.y, e.x, e.y);
            if (d < bestDist || (d == bestDist && e.Id < best.Id)) { best = e; bestDist = d; }
        }
        return best;
    }

    private static bool CanTarget(CardData attacker, CardData victim)
    {
        if (attacker.canTarget == TargetMask.None) return true;   // nothing ticked = anything
        TargetMask flag = victim.mobilityType switch
        {
            MobilityType.Flying => TargetMask.Flying,
            MobilityType.Teleporting => TargetMask.Teleporting,
            _ => TargetMask.Ground
        };
        return (attacker.canTarget & flag) != 0;
    }

   private void SendCombatFx(List<Hit> hits, float delay)
    {
        foreach (var h in hits)
            for (int slot = 1; slot <= 2; slot++)
            {
                if (!clientOfSlot.TryGetValue(slot, out ulong id)) continue;
                var v = visible[slot - 1];
                bool sees = h.a.slot == slot || h.t.slot == slot ||
                            v[BoardRules.Index(h.ax, h.ay)] || v[BoardRules.Index(h.tx, h.ty)];
                if (sees)
                    CombatFxRpc(h.aid, h.tid, h.ax, h.ay, h.tx, h.ty, h.dmg, h.t.slot, delay,
                                RpcTarget.Single(id, RpcTargetUse.Temp));
            }
    }


    // ======================= Pathfinding =======================

    private List<Vector2Int> FindPath(ServerUnit u, Vector2Int goal)
    {
        int range = Mathf.Max(0, u.card.movementRange);
        if (range == 0) return null;

        if (u.card.mobilityType == MobilityType.Teleporting)
        {
            int jx = Mathf.Clamp(goal.x - u.x, -range, range);
            int jy = Mathf.Clamp(goal.y - u.y, -range, range);
            if (jx == 0 && jy == 0) return null;
            return new List<Vector2Int> { new Vector2Int(u.x + jx, u.y + jy) };
        }

        bool flying = u.card.mobilityType == MobilityType.Flying;
        const int N = BoardRules.Size * BoardRules.Size;
        var cost = new float[N];
        var prev = new int[N];
        var done = new bool[N];
        for (int i = 0; i < N; i++) { cost[i] = float.MaxValue; prev[i] = -1; }

        Vector2 a = new Vector2(u.x, u.y);
        Vector2 ab = new Vector2(goal.x, goal.y) - a;
        float abLen = ab.magnitude;

        int start = BoardRules.Index(u.x, u.y);
        int goalIdx = BoardRules.Index(goal.x, goal.y);
        cost[start] = 0f;

        while (true)
        {
            int best = -1;
            float bestCost = float.MaxValue;
            for (int i = 0; i < N; i++)
                if (!done[i] && cost[i] < bestCost) { bestCost = cost[i]; best = i; }
            if (best < 0 || best == goalIdx) break;
            done[best] = true;

            int cx = best % BoardRules.Size, cy = best / BoardRules.Size;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = cx + dx, ny = cy + dy;
                    if (!BoardRules.InBounds(nx, ny)) continue;
                    int ni = BoardRules.Index(nx, ny);
                    if (done[ni]) continue;
                    if (!flying && ni != goalIdx && UnitAt(nx, ny) != null) continue;

                    // 1 per step, plus a tiny penalty for straying from the straight line to the goal
                    float dev = abLen > 0.01f ? Mathf.Abs(ab.x * (ny - a.y) - ab.y * (nx - a.x)) / abLen : 0f;
                    float c = cost[best] + 1f + 0.001f * dev;
                    if (c < cost[ni]) { cost[ni] = c; prev[ni] = best; }
                }
        }

        if (prev[goalIdx] < 0) return null;

        var path = new List<Vector2Int>();
        for (int i = goalIdx; i != start; i = prev[i])
            path.Add(new Vector2Int(i % BoardRules.Size, i / BoardRules.Size));
        path.Reverse();
        if (path.Count > range) path.RemoveRange(range, path.Count - range);   // never beyond movementRange
        return path;
    }

    // ======================= Helpers =======================

    private static int SlotOf(ulong clientId) => clientId == NetworkManager.ServerClientId ? 1 : 2;

    private static bool CanMove(CardData c) => c.cardType != CardType.Building && c.movementRange > 0;

    private bool CanEditOrders(int slot)
    {
        var tm = TurnManager.Instance;
        return tm != null && tm.Phase.Value == TurnPhase.Planning && !tm.IsReady(slot) &&
               (GameFlow.Instance == null || !GameFlow.Instance.IsGameOver);
    }

    private ServerUnit Find(ulong id) => units.Find(u => u.Id == id);
    private ServerUnit UnitAt(int x, int y) => units.Find(u => u.x == x && u.y == y);

    private void PushOrders(int slot)
    {
        if (!clientOfSlot.TryGetValue(slot, out ulong id)) return;
        var ids = new List<ulong>();
        var xs = new List<int>();
        var ys = new List<int>();
        foreach (var u in units)
            if (u.slot == slot && u.hasOrder) { ids.Add(u.Id); xs.Add(u.order.x); ys.Add(u.order.y); }
        SetOrdersRpc(ids.ToArray(), xs.ToArray(), ys.ToArray(), RpcTarget.Single(id, RpcTargetUse.Temp));
    }

    private void FillPositions()
    {
        posBuffer.Clear();
        foreach (var u in units) posBuffer.Add(new UnitPos(u.slot, u.x, u.y));
    }

    private void Recompute(int slot)
    {
        var v = visible[slot - 1];
        System.Array.Clear(v, 0, v.Length);

        for (int y = 0; y < BoardRules.Size; y++)
            if (BoardRules.IsHomeRow(slot, y))
                for (int x = 0; x < BoardRules.Size; x++) v[BoardRules.Index(x, y)] = true;

        foreach (var u in units)
        {
            if (u.slot != slot) continue;
            int r = Mathf.Max(0, u.card.sightRange);
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int nx = u.x + dx, ny = u.y + dy;
                    if (BoardRules.InBounds(nx, ny)) v[BoardRules.Index(nx, ny)] = true;
                }
        }
    }

    // Real fog of war: enemy units in the dark do not exist on that player's machine
    private void UpdateObservers(int viewerSlot)
    {
        if (!clientOfSlot.TryGetValue(viewerSlot, out ulong id)) return;
        if (id == NetworkManager.ServerClientId) return;   // host: handled by BoardUnit renderers

        var v = visible[viewerSlot - 1];
        foreach (var u in units)
        {
            bool shouldSee = u.slot == viewerSlot || v[BoardRules.Index(u.x, u.y)];
            bool sees = u.no.IsNetworkVisibleTo(id);
            if (shouldSee && !sees) u.no.NetworkShow(id);
            else if (!shouldSee && sees) u.no.NetworkHide(id);
        }
    }

    private void Push(int slot)
    {
        if (!clientOfSlot.TryGetValue(slot, out ulong id)) return;
        SetVisibilityRpc(visible[slot - 1], RpcTarget.Single(id, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void SetVisibilityRpc(bool[] newVisible, RpcParams rpcParams)
    {
        if (BoardView.Instance != null) BoardView.Instance.ApplyVisibility(newVisible);
    }
}