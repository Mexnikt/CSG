using UnityEngine;
using Unity.Netcode;
using System.Collections;

public enum GamePhase { Planning, Execution, GameOver }

public class TurnManager : NetworkBehaviour {
    [Header("Turn State")]
    public NetworkVariable<int> currentRound = new NetworkVariable<int>(1);
    public NetworkVariable<GamePhase> currentPhase = new NetworkVariable<GamePhase>(GamePhase.Planning);

    [Header("Timer & Lobby Settings")]
    public float planningTimeLimit = 60f;
    private float currentTimer;

    [Header("Player Ready Status")]
    public bool playerOneReady = false;
    public bool playerTwoReady = false;

    [Header("References")]
    public CardManager cardManager;
    public VisionManager visionManager;

    public override void OnNetworkSpawn() {
        if (IsServer) {
            currentRound.Value = 1;
            currentPhase.Value = GamePhase.Planning;
        }
        if (cardManager == null) cardManager = FindAnyObjectByType<CardManager>();
        if (visionManager == null) visionManager = FindAnyObjectByType<VisionManager>();

        InitializeGame();
    }

    void InitializeGame() {
        currentTimer = planningTimeLimit;
        if (IsServer && cardManager != null) {
            cardManager.playerOne.currentPoints = 5;
            cardManager.playerTwo.currentPoints = 5;
        }
        Debug.Log($"--- Round {currentRound.Value} Started: Planning Phase ---");
    }

    void Update() {
        if (!IsServer) return;

        if (currentPhase.Value == GamePhase.Planning) {
            HandlePlanningTimer();
        }
    }

    void HandlePlanningTimer() {
        currentTimer -= Time.deltaTime;

        if (currentTimer <= 0f || (playerOneReady && playerTwoReady)) {
            TransitionToExecutionPhase();
        }
    }

    public void SubmitPlayerReady(int playerID) {
        if (currentPhase.Value != GamePhase.Planning) return;

        if (playerID == 1) playerOneReady = true;
        if (playerID == 2) playerTwoReady = true;

        Debug.Log($"Player {playerID} is Ready.");

        if (playerOneReady && playerTwoReady) {
            TransitionToExecutionPhase();
        }
    }

    void TransitionToExecutionPhase() {
        currentPhase.Value = GamePhase.Execution;
        playerOneReady = false;
        playerTwoReady = false;

        Debug.Log("--- Transitioning to Execution Phase ---");
        StartCoroutine(ExecuteTurnActionsRoutine());
    }

    IEnumerator ExecuteTurnActionsRoutine() {
        yield return new WaitForSeconds(3f); 

        if (CheckWinConditions()) {
            currentPhase.Value = GamePhase.GameOver;
            Debug.Log("--- Game Over ---");
            yield break;
        }

        StartNextRound();
    }

    bool CheckWinConditions() {
        return false; 
    }

    void StartNextRound() {
        currentRound.Value++;
        currentTimer = planningTimeLimit;
        currentPhase.Value = GamePhase.Planning;

        if (cardManager != null) {
            cardManager.playerOne.currentPoints = 5 + (currentRound.Value - 1);
            cardManager.playerTwo.currentPoints = 5 + (currentRound.Value - 1);
        }

        DealNewCardsToPlayers();
        if (visionManager != null) visionManager.RecalculateVision();

        Debug.Log($"--- Round {currentRound.Value} Started ---");
    }

    void DealNewCardsToPlayers() {
        Debug.Log("Dealing new cards to Player 1 and Player 2 hands...");
    }
}