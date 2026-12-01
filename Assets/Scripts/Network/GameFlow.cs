using System;
using Unity.Netcode;

public enum EndReason { Forfeit, Disconnect }

public class GameFlow : NetworkBehaviour
{
    public static GameFlow Instance { get; private set; }

    /// (winnerSlot, reason). Raised on every machine that is still connected.
    public static event Action<int, EndReason> GameOver;

    /// 1 = host, 2 = client
    public static int LocalSlot =>
        NetworkManager.Singleton != null &&
        NetworkManager.Singleton.LocalClientId != NetworkManager.ServerClientId ? 2 : 1;

    private bool gameOver;   // only meaningful on the server
    public bool IsGameOver => gameOver; 

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer)
            NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
        if (NetworkManager != null)
            NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
    }

    // ---------- Called by the local player's UI ----------

    /// The in-game menu's "return to lobby" button: leaving a running match = forfeit.
    public void RequestForfeit()
    {
        if (IsServer) EndGame(loserSlot: 1, EndReason.Forfeit);
        else ForfeitRpc();
    }

    /// The result screen's button: sends both players to the lobby.
    public void RequestReturnToLobby()
    {
        if (IsServer) ReturnIfOver();
        else ReturnToLobbyRpc();
    }

    // ---------- Server side ----------

    private void OnClientDisconnected(ulong clientId)
    {
        if (clientId == NetworkManager.ServerClientId) return;   // the host itself shutting down
        EndGame(loserSlot: 2, EndReason.Disconnect);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ForfeitRpc(RpcParams rpcParams = default)
    {
        int slot = rpcParams.Receive.SenderClientId == NetworkManager.ServerClientId ? 1 : 2;
        EndGame(slot, EndReason.Forfeit);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ReturnToLobbyRpc() => ReturnIfOver();

    private void ReturnIfOver()
    {
        if (!gameOver) return;   // a running match can only be left through a forfeit
        _ = ConnectionManager.Instance.ReturnToLobbyAsync();
    }

    private void EndGame(int loserSlot, EndReason reason)
    {
        if (!IsServer || gameOver) return;
        gameOver = true;

        int winnerSlot = loserSlot == 1 ? 2 : 1;
        GameOverRpc(winnerSlot, reason);
    }

    [Rpc(SendTo.Everyone)]
    private void GameOverRpc(int winnerSlot, EndReason reason)
    {
        GameOver?.Invoke(winnerSlot, reason);
    }
}