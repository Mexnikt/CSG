using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TurnUI : MonoBehaviour
{
    [SerializeField] private TMP_Text turnText;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private TMP_Text phaseText;
    [SerializeField] private Button readyButton;
    [SerializeField] private TMP_Text readyButtonText;
    [SerializeField] private GameObject opponentReadyIndicator;   // optional

    private void Start() => readyButton.onClick.AddListener(OnReadyClicked);

    private void OnReadyClicked()
    {
        var tm = TurnManager.Instance;
        if (tm == null || tm.Phase.Value != TurnPhase.Planning) return;
        tm.SetReadyRpc(!tm.IsReady(GameFlow.LocalSlot));
    }

    private void Update()
    {
        var tm = TurnManager.Instance;
        if (tm == null) return;

        int me = GameFlow.LocalSlot;
        bool planning = tm.Phase.Value == TurnPhase.Planning;
        bool ready = tm.IsReady(me);

        if (turnText) turnText.text = $"Turn {tm.Turn.Value}";
        if (timerText) timerText.text = planning ? Mathf.CeilToInt(tm.TimeLeft).ToString() : "";
        if (phaseText) phaseText.text = planning ? "Planning" : tm.Phase.Value == TurnPhase.Resolving ? "Resolving..." : "";
        if (readyButtonText) readyButtonText.text = ready ? "Cancel" : "Ready";
        readyButton.interactable = planning;
        if (opponentReadyIndicator) opponentReadyIndicator.SetActive(tm.IsReady(me == 1 ? 2 : 1));
    }
}