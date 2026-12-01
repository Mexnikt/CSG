using System.Collections;
using TMPro;
using UnityEngine;

public class BoardFx : MonoBehaviour
{
    private static float S => BoardView.Instance != null ? BoardView.Instance.TileWorldSize : 1f;
    private static BoardFx instance;
    private static BoardFx I
    {
        get
        {
            if (instance == null) instance = new GameObject("BoardFx").AddComponent<BoardFx>();
            return instance;
        }
    }

    private static Material lineMat;
    private static Material LineMat
    {
        get
        {
            if (lineMat == null) lineMat = new Material(Shader.Find("Sprites/Default"));
            return lineMat;
        }
    }

    public static Coroutine Run(IEnumerator routine) => I.StartCoroutine(routine);

    public static void Ring(Vector3 pos, Color color, float radius, float time) =>
        Run(RingRoutine(pos, color, radius, time));

    public static void Popup(Vector3 pos, string text, Color color) =>
        Run(PopupRoutine(pos, text, color));

    // ---------- Expanding ring ----------
    private static IEnumerator RingRoutine(Vector3 pos, Color color, float radius, float time)
    {
        float s = S;
        var go = new GameObject("Ring");
        go.transform.SetParent(I.transform);
        go.transform.position = pos + Vector3.up * 0.05f * s;

        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = 40;
        lr.material = LineMat;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        for (int i = 0; i < 40; i++)
        {
            float a = i / 40f * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
        }

        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            go.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, radius, 1f - (1f - k) * (1f - k)) * s;
            lr.widthMultiplier = Mathf.Lerp(0.14f, 0.01f, k) * s;
            var c = color; c.a = 1f - k;
            lr.startColor = lr.endColor = c;
            yield return null;
        }
        Destroy(go);
    }

    // ---------- Projectile tracer (use with "yield return") ----------
    public static IEnumerator Tracer(Vector3 a, Vector3 b, float time, Color color)
    {
        var go = new GameObject("Tracer");
        go.transform.SetParent(I.transform);
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.useWorldSpace = true;
        lr.material = LineMat;
        lr.widthMultiplier = 0.1f * S;
        lr.startColor = new Color(color.r, color.g, color.b, 0f);
        lr.endColor = color;

        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            lr.SetPosition(0, Vector3.Lerp(a, b, Mathf.Max(0f, k - 0.3f)));
            lr.SetPosition(1, Vector3.Lerp(a, b, k));
            yield return null;
        }
        Destroy(go);
    }

    // ---------- Floating damage number ----------
    private static IEnumerator PopupRoutine(Vector3 pos, string text, Color color)
    {
        float s = S;
        var go = new GameObject("Popup");
        go.transform.SetParent(I.transform);
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * s;

        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = 6f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.sortingOrder = 100;

        const float time = 0.9f;
        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = t / time;
            var cam = UnityEngine.Camera.main;
            if (cam != null) go.transform.rotation = cam.transform.rotation;
            go.transform.position = pos + Vector3.up * (k * 0.9f * s);
            tmp.alpha = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
            yield return null;
        }
        Destroy(go);
    }
}