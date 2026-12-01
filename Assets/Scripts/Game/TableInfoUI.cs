using TMPro;
using UnityEngine;

public class TableInfoUI : MonoBehaviour
{
    [Header("Me")]
    [SerializeField] private TMP_Text myDeckText;
    [SerializeField] private TMP_Text myDiscardText;
    [SerializeField] private TMP_Text myPointsText;

    [Header("Opponent")]
    [SerializeField] private TMP_Text oppDeckText;
    [SerializeField] private TMP_Text oppHandText;
    [SerializeField] private TMP_Text oppPointsText;

    private bool hooked;

    private void Update()
    {
        if (hooked) return;
        var cm = CardManager.Instance;
        if (cm == null) return;
        cm.InfoChanged += Refresh;
        hooked = true;
        Refresh();
    }

    private void OnDestroy()
    {
        if (hooked && CardManager.Instance != null) CardManager.Instance.InfoChanged -= Refresh;
    }

    private void Refresh()
    {
        var cm = CardManager.Instance;
        var me = cm.MyInfo;
        var opp = cm.OpponentInfo;

        if (myDeckText) myDeckText.text = me.deckCount.ToString();
        if (myDiscardText) myDiscardText.text = me.discardCount.ToString();
        if (myPointsText) myPointsText.text = me.points.ToString();
        if (oppDeckText) oppDeckText.text = opp.deckCount.ToString();
        if (oppHandText) oppHandText.text = opp.handCount.ToString();
        if (oppPointsText) oppPointsText.text = opp.points.ToString();
    }
}