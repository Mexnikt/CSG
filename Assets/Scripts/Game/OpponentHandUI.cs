using System.Collections.Generic;
using UnityEngine;

public class OpponentHandUI : MonoBehaviour
{
    [SerializeField] private RectTransform root;            // this object's RectTransform, pivot (0.5, 0.5)
    [SerializeField] private RectTransform cardBackPrefab;
    [SerializeField] private float maxSpacing = 45f;
    [SerializeField] private float maxWidth = 450f;
    [SerializeField] private float followSpeed = 10f;

    private readonly List<RectTransform> backs = new List<RectTransform>();
    private bool hooked;

    private void Update()
    {
        if (!hooked)
        {
            var cm = CardManager.Instance;
            if (cm == null) return;
            cm.InfoChanged += Refresh;
            hooked = true;
            Refresh();
        }
        Layout();
    }

    private void OnDestroy()
    {
        if (hooked && CardManager.Instance != null) CardManager.Instance.InfoChanged -= Refresh;
    }

    private void Refresh()
    {
        int target = CardManager.Instance.OpponentInfo.handCount;
        while (backs.Count < target)
        {
            var b = Instantiate(cardBackPrefab, root);
            b.anchorMin = b.anchorMax = b.pivot = new Vector2(0.5f, 0.5f);
            b.anchoredPosition = Vector2.zero;
            backs.Add(b);
        }
        while (backs.Count > target)
        {
            Destroy(backs[backs.Count - 1].gameObject);
            backs.RemoveAt(backs.Count - 1);
        }
    }

    private void Layout()
    {
        int n = backs.Count;
        float spacing = n > 1 ? Mathf.Min(maxSpacing, maxWidth / (n - 1)) : 0f;
        float mid = (n - 1) * 0.5f;
        float k = 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime);

        for (int i = 0; i < n; i++)
        {
            float off = i - mid;
            Vector2 target = new Vector2(off * spacing, 0f);
            backs[i].anchoredPosition = Vector2.Lerp(backs[i].anchoredPosition, target, k);
            backs[i].localRotation = Quaternion.Euler(0f, 0f, off * -3f);
        }
    }
}