using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class BoardUnit : NetworkBehaviour
{
    public const float DeathTime = 0.9f;
    public const float HitDelay = 0.25f;    // projectile flight time; the damage lands after it

    public static readonly List<BoardUnit> All = new List<BoardUnit>();

    public readonly NetworkVariable<int> Slot = new NetworkVariable<int>();
    public readonly NetworkVariable<int> X = new NetworkVariable<int>();
    public readonly NetworkVariable<int> Y = new NetworkVariable<int>();
    public readonly NetworkVariable<int> Health = new NetworkVariable<int>();
    public readonly NetworkVariable<int> MaxHealth = new NetworkVariable<int>();
    public readonly NetworkVariable<int> CardId = new NetworkVariable<int>();
    public readonly NetworkVariable<double> PlacedAt = new NetworkVariable<double>();

    [Header("Movement")]
    [SerializeField] private float moveSpeedTiles = 2f;   // tiles per second

    [Header("Health bar (sizes are in tiles)")]
    [SerializeField] private float barWidthTiles = 0.8f;
    [SerializeField] private float barThicknessTiles = 0.1f;
    [SerializeField] private float barMarginTiles = 0.1f;      // gap above the model
    [SerializeField] private float maxBarHeightTiles = 1.5f;   // cap, in case the model's bounds are odd
    [SerializeField] private bool hideBarWhenFull = false;

    [Header("Animation")]
    [SerializeField] private float spawnDuration = 0.5f;
    [SerializeField] private float lungeDistance = 0.25f;   // negative = recoil backwards
    [SerializeField] private Color hitFlashColor = new Color(1f, 0.15f, 0.1f);

    public float BarHeight { get; private set; } = 1.5f;

    private Renderer[] renderers;
    private BoardView board;
    private UnitHealthBar bar;

    private Vector3 basePos, faceDir = Vector3.forward;
    private Vector3 shake, lunge, drop;
    private Vector3 baseScale = Vector3.one;

    private bool showing, dying, spawning, spawnPending;
    private float spawnUntil;

    private Color[] origColors;
    private int[] colorProp;
    private MaterialPropertyBlock mpb;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    // ---------- Lifecycle ----------

    public override void OnNetworkSpawn()
    {
        All.Add(this);
        renderers = GetComponentsInChildren<Renderer>(true);
        baseScale = transform.localScale;
        mpb = new MaterialPropertyBlock();
        CacheColors();

        Slot.OnValueChanged += OnChanged;
        X.OnValueChanged += OnChanged;
        Y.OnValueChanged += OnChanged;
        MaxHealth.OnValueChanged += OnChanged;
        Health.OnValueChanged += OnHealthChanged;

        board = BoardView.Instance;
        if (board != null)
        {
            board.VisibilityChanged += Refresh;
            if (!IsServer) transform.position = board.TileCenter(X.Value, Y.Value);
        }
        basePos = transform.position;
        faceDir = transform.forward;

        float tile = board != null ? board.TileWorldSize : 1f;
        BarHeight = ComputeBarHeight(tile);
        bar = UnitHealthBar.Create(transform, BarHeight, barWidthTiles * tile, barThicknessTiles * tile);

        Refresh();
        RefreshBar();
        if (!IsServer && NetworkManager.ServerTime.Time - PlacedAt.Value < 1.0) PlaySpawn();
    }

    public override void OnNetworkDespawn()
    {
        All.Remove(this);
        Slot.OnValueChanged -= OnChanged;
        X.OnValueChanged -= OnChanged;
        Y.OnValueChanged -= OnChanged;
        MaxHealth.OnValueChanged -= OnChanged;
        Health.OnValueChanged -= OnHealthChanged;
        if (board != null) board.VisibilityChanged -= Refresh;
        if (bar != null) Destroy(bar.gameObject);
    }

    private void Update()
    {
        if (board == null) board = BoardView.Instance;
        if (board == null || !IsSpawned || dying) return;

        Vector3 target = board.TileCenter(X.Value, Y.Value);
        Vector3 flat = target - basePos;
        flat.y = 0f;
        basePos = Vector3.MoveTowards(basePos, target, moveSpeedTiles * board.TileWorldSize * Time.deltaTime);
        if (flat.sqrMagnitude > 0.01f) faceDir = flat.normalized;

        transform.position = basePos + shake + lunge + drop;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(faceDir), 10f * Time.deltaTime);
    }

    // ---------- Visibility and bar ----------

    private void OnChanged(int a, int b)
    {
        Refresh();
        RefreshBar();
    }

    private void OnHealthChanged(int oldValue, int newValue)
    {
        RefreshBar();
        if (newValue <= 0 && oldValue > 0) PlayDeath();
    }

    // Own units are always shown. Enemy units only on tiles this player can currently see.
    private void Refresh()
    {
        if (renderers == null) return;
        showing = Slot.Value == GameFlow.LocalSlot || board == null || board.IsVisible(X.Value, Y.Value);
        foreach (var r in renderers) if (r != null) r.enabled = showing;
        RefreshBarVisibility();
        TryStartSpawn();
    }

    private void RefreshBar()
    {
        if (bar == null) return;
        bar.SetFriendly(Slot.Value == GameFlow.LocalSlot);
        bar.SetHealth(Health.Value, MaxHealth.Value);
        RefreshBarVisibility();
    }

    private void RefreshBarVisibility()
    {
        if (bar == null) return;
        bool full = hideBarWhenFull && Health.Value >= MaxHealth.Value;
        bar.SetVisible(showing && !dying && !spawning && !full);
    }

    private float ComputeBarHeight(float tile)
    {
        Bounds b = default;
        bool has = false;
        foreach (var r in renderers)
        {
            if (r == null || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }
        float top = has ? b.max.y - transform.position.y : tile;
        return Mathf.Clamp(top, 0.3f * tile, maxBarHeightTiles * tile) + barMarginTiles * tile;
    }

    // ---------- Spawn ----------

    /// Server calls this right after placing; clients call it when a freshly placed unit appears.
    public void PlaySpawn()
    {
        spawning = true;
        spawnPending = true;
        spawnUntil = Time.time + 1f;
        RefreshBarVisibility();
        TryStartSpawn();
    }

    // The enemy's unit may arrive a moment before the visibility update, so wait up to 1 s for it
    private void TryStartSpawn()
    {
        if (!spawnPending) return;
        if (Time.time > spawnUntil) { spawnPending = false; spawning = false; RefreshBarVisibility(); return; }
        if (!showing) return;

        spawnPending = false;
        StartCoroutine(SpawnRoutine());
    }

    private IEnumerator SpawnRoutine()
    {
        Color ring = Slot.Value == GameFlow.LocalSlot ? new Color(0.4f, 0.9f, 1f) : new Color(1f, 0.4f, 0.3f);
        BoardFx.Ring(basePos, ring, 0.9f, 0.5f);

        float t = 0f;
        while (t < spawnDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / spawnDuration);
            transform.localScale = baseScale * EaseOutBack(k);
            drop = Vector3.up * ((1f - k) * (1f - k) * 1.2f);   // drops in from above
            yield return null;
        }
        transform.localScale = baseScale;
        drop = Vector3.zero;
        spawning = false;
        RefreshBarVisibility();
    }

    private static float EaseOutBack(float k)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float m = k - 1f;
        return 1f + c3 * m * m * m + c1 * m * m;
    }

    // ---------- Combat ----------

    public void PlayAttack(Vector3 targetWorld)
    {
        if (dying || !showing) return;
        Vector3 d = targetWorld - basePos;
        d.y = 0f;
        if (d.sqrMagnitude > 0.001f) faceDir = d.normalized;
        StartCoroutine(LungeRoutine(faceDir));
    }

    private IEnumerator LungeRoutine(Vector3 dir)
    {
        const float time = 0.25f;
        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            lunge = dir * (lungeDistance * Mathf.Sin(Mathf.Clamp01(t / time) * Mathf.PI));
            yield return null;
        }
        lunge = Vector3.zero;
    }

    public void PlayHit()
    {
        if (dying || !showing) return;
        StartCoroutine(HitRoutine());
    }

    private IEnumerator HitRoutine()
    {
        const float time = 0.3f;
        float t = 0f;
        while (t < time && !dying)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            shake = Random.insideUnitSphere * (0.08f * (1f - k));
            shake.y = 0f;
            Tint(hitFlashColor, 1f - k);
            yield return null;
        }
        shake = Vector3.zero;
        if (!dying) ClearTint();
    }

    // ---------- Death ----------

    private void PlayDeath()
    {
        if (dying) return;
        dying = true;
        RefreshBarVisibility();
        if (showing) StartCoroutine(DeathRoutine());
    }

    private IEnumerator DeathRoutine()
    {
        BoardFx.Ring(basePos, new Color(1f, 0.35f, 0.2f), 1.3f, 0.6f);

        Quaternion startRot = transform.rotation;
        Color burnt = new Color(0.2f, 0.05f, 0.05f);
        float t = 0f;
        while (t < DeathTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / DeathTime);
            transform.localScale = baseScale * (1f - k * k);
            transform.rotation = startRot * Quaternion.Euler(0f, k * 120f, k * 20f);
            transform.position = basePos + Vector3.down * (k * 0.5f);
            Tint(Color.Lerp(hitFlashColor, burnt, k), 1f);
            yield return null;
        }
    }

    // ---------- Tinting (works with URP _BaseColor and built-in _Color) ----------

    private void CacheColors()
    {
        origColors = new Color[renderers.Length];
        colorProp = new int[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            colorProp[i] = -1;
            var r = renderers[i];
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            var m = r.sharedMaterial;
            if (m == null) continue;
            if (m.HasProperty(BaseColorId)) { colorProp[i] = BaseColorId; origColors[i] = m.GetColor(BaseColorId); }
            else if (m.HasProperty(ColorId)) { colorProp[i] = ColorId; origColors[i] = m.GetColor(ColorId); }
        }
    }

    private void Tint(Color color, float amount)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            if (colorProp[i] < 0 || renderers[i] == null) continue;
            renderers[i].GetPropertyBlock(mpb);
            mpb.SetColor(colorProp[i], Color.Lerp(origColors[i], color, amount));
            renderers[i].SetPropertyBlock(mpb);
        }
    }

    private void ClearTint()
    {
        for (int i = 0; i < renderers.Length; i++)
            if (colorProp[i] >= 0 && renderers[i] != null) renderers[i].SetPropertyBlock(null);
    }

    // ---------- Static: called from the host's combat RPC ----------

    public static void PlayCombatFx(ulong attackerId, ulong targetId, int ax, int ay, int tx, int ty,
                                    int damage, int targetSlot, float delay)
    {
        BoardFx.Run(CombatRoutine(attackerId, targetId, ax, ay, tx, ty, damage, targetSlot, delay));
    }

    private static IEnumerator CombatRoutine(ulong aid, ulong tid, int ax, int ay, int tx, int ty,
                                             int damage, int targetSlot, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);   // wait until the units finished moving

        var board = BoardView.Instance;
        if (board == null) yield break;

        BoardUnit attacker = Get(aid), victim = Get(tid);
        Vector3 from = board.TileCenter(ax, ay), to = board.TileCenter(tx, ty);
        Vector3 lift = Vector3.up * 0.5f;

        if (attacker != null) attacker.PlayAttack(to);
        yield return BoardFx.Tracer(from + lift, to + lift, HitDelay, new Color(1f, 0.85f, 0.4f));

        BoardFx.Ring(to, new Color(1f, 0.5f, 0.2f), 0.6f, 0.3f);
        if (victim != null) victim.PlayHit();

        Color c = targetSlot == GameFlow.LocalSlot ? new Color(1f, 0.3f, 0.25f) : new Color(1f, 0.95f, 0.4f);
        float h = victim != null ? victim.BarHeight : 1.2f;
        BoardFx.Popup(to + Vector3.up * h, damage.ToString(), c);
    }

    private static BoardUnit Get(ulong id)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null) return null;
        return nm.SpawnManager.SpawnedObjects.TryGetValue(id, out var no) && no != null
            ? no.GetComponent<BoardUnit>() : null;
    }
}