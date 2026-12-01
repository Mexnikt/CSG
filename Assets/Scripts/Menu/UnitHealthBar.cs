using UnityEngine;

public class UnitHealthBar : MonoBehaviour
{
    private static Sprite pixel;

    private SpriteRenderer back, trail, fill;
    private Transform target;
    private float height, width, thick;

    private float target01, shown, trailShown = 1f;

    private static readonly Color FriendlyColor = new Color(0.25f, 0.85f, 0.35f);
    private static readonly Color EnemyColor = new Color(0.9f, 0.25f, 0.2f);

    public static UnitHealthBar Create(Transform target, float height, float width, float thickness)
    {
        var go = new GameObject("HealthBar");
        var bar = go.AddComponent<UnitHealthBar>();
        bar.target = target;
        bar.height = height;
        bar.width = width;
        bar.thick = thickness;
        bar.Build();
        return bar;
    }

    private void Build()
    {
        if (pixel == null)
        {
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0f, 0.5f), 1f);   // pivot: left edge
        }

        back = Part("Back", new Color(0.05f, 0.05f, 0.05f, 0.85f), 0);
        trail = Part("Trail", new Color(1f, 0.85f, 0.3f), 1);
        fill = Part("Fill", FriendlyColor, 2);

        float pad = thick * 0.3f;
        back.transform.localPosition = new Vector3(-width * 0.5f - pad, 0f, 0f);
        back.transform.localScale = new Vector3(width + pad * 2f, thick + pad * 2f, 1f);
        trail.transform.localPosition = fill.transform.localPosition = new Vector3(-width * 0.5f, 0f, 0f);
    }

    private SpriteRenderer Part(string partName, Color color, int order)
    {
        var go = new GameObject(partName);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = pixel;
        sr.color = color;
        sr.sortingOrder = order;
        sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sr.receiveShadows = false;
        return sr;
    }

    public void SetFriendly(bool friendly) => fill.color = friendly ? FriendlyColor : EnemyColor;

    public void SetHealth(int hp, int max) =>
        target01 = max > 0 ? Mathf.Clamp01((float)hp / max) : 0f;

    public void SetVisible(bool visible) => back.enabled = trail.enabled = fill.enabled = visible;

    private void LateUpdate()
    {
        if (target == null) { Destroy(gameObject); return; }

        transform.position = target.position + Vector3.up * height;
        var cam = UnityEngine.Camera.main;
        if (cam != null) transform.rotation = cam.transform.rotation;

        shown = Mathf.Lerp(shown, target01, 1f - Mathf.Exp(-14f * Time.deltaTime));
        trailShown = trailShown > target01
            ? Mathf.Max(target01, trailShown - 0.5f * Time.deltaTime)
            : target01;

        fill.transform.localScale = new Vector3(width * shown, thick, 1f);
        trail.transform.localScale = new Vector3(width * trailShown, thick, 1f);
    }
}