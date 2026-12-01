using System.Collections;
using Unity.Netcode;
using UnityEngine;

public enum TurnPhase : byte { Waiting, Planning, Resolving }

public class TurnManager : NetworkBehaviour
{
    public static TurnManager Instance { get; private set; }

    [SerializeField] private float planningTime = 45f;
    [SerializeField] private float resolveTime = 3f;
    [SerializeField] private int drawPerTurn = 1;
    [SerializeField] private int pointsPerTurn = 2;

    public readonly NetworkVariable<TurnPhase> Phase = new NetworkVariable<TurnPhase>(TurnPhase.Waiting);
    public readonly NetworkVariable<int> Turn = new NetworkVariable<int>(0);
    public readonly NetworkVariable<double> PlanningDeadline = new NetworkVariable<double>(0);
    public readonly NetworkVariable<byte> ReadyMask = new NetworkVariable<byte>(0);   // bit 0 = slot 1, bit 1 = slot 2

    public bool IsReady(int slot) => (ReadyMask.Value & (1 << (slot - 1))) != 0;

    public float TimeLeft => Phase.Value == TurnPhase.Planning
        ? Mathf.Max(0f, (float)(PlanningDeadline.Value - NetworkManager.ServerTime.Time))
        : 0f;

    private bool GameOver => GameFlow.Instance != null && GameFlow.Instance.IsGameOver;

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer) StartCoroutine(Begin());
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
    }

    private IEnumerator Begin()
    {
        while (CardManager.Instance == null || !CardManager.Instance.DealComplete) yield return null;
        yield return new WaitForSeconds(1f);   // let the cards fly in
        BeginPlanning();
    }

    private void BeginPlanning()
    {
        if (GameOver) return;
        Turn.Value++;
        ReadyMask.Value = 0;
        PlanningDeadline.Value = NetworkManager.ServerTime.Time + planningTime;
        Phase.Value = TurnPhase.Planning;
        CardManager.Instance.PlanningOpen = true;
    }

    private void Update()
    {
        if (!IsSpawned || !IsServer || Phase.Value != TurnPhase.Planning) return;
        if (NetworkManager.ServerTime.Time >= PlanningDeadline.Value) StartResolve();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void SetReadyRpc(bool ready, RpcParams rpcParams = default)
    {
        if (Phase.Value != TurnPhase.Planning || GameOver) return;
        int slot = rpcParams.Receive.SenderClientId == NetworkManager.ServerClientId ? 1 : 2;
        byte bit = (byte)(1 << (slot - 1));
        ReadyMask.Value = ready ? (byte)(ReadyMask.Value | bit) : (byte)(ReadyMask.Value & ~bit);

        if (ReadyMask.Value == 3) StartResolve();
    }

    private void StartResolve()
    {
        if (Phase.Value != TurnPhase.Planning || GameOver) return;
        Phase.Value = TurnPhase.Resolving;   // also blocks double starts
        StartCoroutine(ResolveRoutine());
    }

    private IEnumerator ResolveRoutine()
    {
        CardManager.Instance.PlanningOpen = false;
        BoardManager.Instance.ServerResolveTurn();

        yield return new WaitForSeconds(resolveTime);
        if (GameOver) yield break;

        for (int slot = 1; slot <= 2; slot++)
        {
            CardManager.Instance.ServerDraw(slot, drawPerTurn);
            CardManager.Instance.ServerAddPoints(slot, pointsPerTurn);
        }
        BeginPlanning();
    }
}