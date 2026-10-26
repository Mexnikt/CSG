using UnityEngine;

public class TileView : MonoBehaviour {
    private Renderer tileRenderer;
    private MaterialPropertyBlock propBlock;
    
    private Color normalColor = Color.white;
    private Color targetColor;
    private Color currentColor;
    
    private float targetEmissionIntensity = 0f;
    private float currentEmissionIntensity = 0f;
    private Color emissionColor = Color.yellow;

    void Awake() {
        tileRenderer = GetComponent<Renderer>();
        propBlock = new MaterialPropertyBlock();
        
        // Cache the default color of the tile
        if (tileRenderer != null) {
            if (tileRenderer.sharedMaterial.HasProperty("_Color")) {
                normalColor = tileRenderer.sharedMaterial.GetColor("_Color");
            } else if (tileRenderer.sharedMaterial.HasProperty("_BaseColor")) {
                normalColor = tileRenderer.sharedMaterial.GetColor("_BaseColor");
            }
        }
        currentColor = normalColor;
        targetColor = normalColor;
    }

    public void SetHighlight(bool isHighlighted, Color highlightCol, float emissionIntensity) {
        targetColor = isHighlighted ? highlightCol : normalColor;
        targetEmissionIntensity = isHighlighted ? emissionIntensity : 0f;
    }

    void Update() {
        // Smoothly lerp color and emission over time for a gradual glowing effect
        currentColor = Color.Lerp(currentColor, targetColor, Time.deltaTime * 12f);
        currentEmissionIntensity = Mathf.Lerp(currentEmissionIntensity, targetEmissionIntensity, Time.deltaTime * 12f);

        if (tileRenderer != null) {
            tileRenderer.GetPropertyBlock(propBlock);
            
            // Apply Base Color (compatible with Standard and URP shaders)
            if (tileRenderer.sharedMaterial.HasProperty("_Color")) {
                propBlock.SetColor("_Color", currentColor);
            } else if (tileRenderer.sharedMaterial.HasProperty("_BaseColor")) {
                propBlock.SetColor("_BaseColor", currentColor);
            }

            // Apply Emission Glow
            if (tileRenderer.sharedMaterial.HasProperty("_EmissionColor")) {
                Color finalEmission = emissionColor * currentEmissionIntensity;
                propBlock.SetColor("_EmissionColor", finalEmission);
            }

            tileRenderer.SetPropertyBlock(propBlock);
        }
    }
    
    public void UpdateTileStateVisual(TileState currentState) {
        if (tileRenderer == null) return;

        propBlock ??= new MaterialPropertyBlock();
        tileRenderer.GetPropertyBlock(propBlock);

        switch (currentState) {
            case TileState.Unknown:
                // Fog of war: Pitch black / hidden
                propBlock.SetColor("_Color", Color.black);
                if (tileRenderer.sharedMaterial.HasProperty("_BaseColor")) 
                    propBlock.SetColor("_BaseColor", Color.black);
                propBlock.SetColor("_EmissionColor", Color.black);
                break;
                
            case TileState.Visible:
            case TileState.Occupied:
                // Restore normal appearance
                propBlock.SetColor("_Color", normalColor);
                if (tileRenderer.sharedMaterial.HasProperty("_BaseColor")) 
                    propBlock.SetColor("_BaseColor", normalColor);
                propBlock.SetColor("_EmissionColor", Color.black);
                break;
        }
        tileRenderer.SetPropertyBlock(propBlock);
    }
}