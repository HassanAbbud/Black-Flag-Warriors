using UnityEngine;

// Makes a pickup read from across the battlefield: a soft point light on it and its material's
// emission, both breathing together. The material needs emission switched on (MAT_HeartGlow);
// the pulse goes through a property block, so the shared material is never changed.
public sealed class GlowPulse : MonoBehaviour
{
    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    const float FullTurn = Mathf.PI * 2f;

    [Tooltip("The glowing mesh. Left empty, the first Renderer on this object or its children.")]
    [SerializeField] private Renderer target;
    [Tooltip("Emission at the bright end of the pulse. HDR: above 1 blooms.")]
    [ColorUsage(false, true)] [SerializeField] private Color emission = new Color(2.5f, 0.25f, 0.3f, 1f);

    [Header("Light")]
    [SerializeField] private Color lightColor = new Color(1f, 0.3f, 0.35f, 1f);
    [Tooltip("Light intensity at the bright end of the pulse.")]
    [SerializeField] private float lightIntensity = 3f;
    [Tooltip("How far the light reaches, metres.")]
    [SerializeField] private float lightRange = 4f;

    [Header("Pulse")]
    [Tooltip("Pulses per second.")]
    [SerializeField] private float pulseSpeed = 1.2f;
    [Tooltip("How far the glow dims at the low end of a pulse. 0 = steady, 1 = fades out completely.")]
    [Range(0f, 1f)] [SerializeField] private float pulseDepth = 0.45f;

    private Light glow;
    private MaterialPropertyBlock block;

    private void Awake()
    {
        if (target == null) target = GetComponentInChildren<Renderer>();
        // Made once per object (the heart is pooled), so nothing is created mid-battle after that.
        glow = GetComponent<Light>();
        if (glow == null) glow = gameObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.shadows = LightShadows.None;
        glow.color = lightColor;
        glow.range = lightRange;
        block = new MaterialPropertyBlock();
    }

    private void Update()
    {
        float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed * FullTurn);
        float strength = 1f - pulseDepth * wave;
        glow.intensity = lightIntensity * strength;
        if (target == null) return;
        target.GetPropertyBlock(block);
        block.SetColor(EmissionColorId, emission * strength);
        target.SetPropertyBlock(block);
    }
}
