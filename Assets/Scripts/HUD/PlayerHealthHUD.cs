using Ahoy.Player;
using UnityEngine;

// Zahim's HP bar, top left, in the same pirate look as the boss bar (BossHealthHUD) and the ship
// bar (PlayerShipHealthHUD): wood panel, gold name, HP on the right, a red fill over a pale trail
// that shows the last chunk of damage. Lives in the HUD layer, not in Ahoy.Player, so the player
// assembly keeps referencing only Core. Listens to PlayerHealth.HealthChanged (Code Patterns 2.5);
// the text is rebuilt only then. Zahim's object is off at sea, so it never overlaps the ship bar.
public sealed class PlayerHealthHUD : MonoBehaviour
{
    [SerializeField] private PlayerHealth health;
    [SerializeField] private bool show = true;
    [Tooltip("Optional. Drag a TTF/OTF font here for a custom look (the other HUD pieces use the project font).")]
    [SerializeField] private Font font;
    [Tooltip("Name over the bar.")]
    [SerializeField] private string playerName = "Zahim";

    [Header("HP Bar")]
    [Tooltip("Panel position and width at 1080p, pixels; scales with the screen (PirateGUI.Scale). Height is set by the layout.")]
    [SerializeField] private Rect barRect = new Rect(20f, 20f, 300f, 26f);
    [SerializeField] private Color fillColor = new Color(0.78f, 0.13f, 0.10f, 1f);
    [Tooltip("The fill fades toward this as health runs out.")]
    [SerializeField] private Color lowFillColor = new Color(0.45f, 0.02f, 0.02f);
    [SerializeField] private Color trailColor = new Color(0.98f, 0.86f, 0.6f, 0.85f);
    [Tooltip("Below this share of health the fill pulses.")]
    [Range(0f, 1f)] [SerializeField] private float lowHealthShare = 0.25f;
    [Tooltip("Seconds the damage trail waits before it catches up with the fill.")]
    [SerializeField] private float trailDelay = 0.5f;
    [Tooltip("Share of the bar per second the damage trail drains at.")]
    [SerializeField] private float trailSpeed = 0.6f;

    private GUIStyle nameStyle, hpStyle;
    private string nameLabel, hpLabel;   // rebuilt only when health changes, never per frame
    private float fill = -1f, trail, trailHoldUntil;
    private bool started;

    private void Awake()
    {
        Debug.Assert(health != null, "PlayerHealthHUD: assign Zahim's PlayerHealth", this);
        nameLabel = string.IsNullOrEmpty(playerName) ? "" : playerName.ToUpperInvariant();
    }

    private void OnEnable()
    {
        if (health == null) return;
        health.HealthChanged += OnHealthChanged;
        // This bar sits on Zahim, who is switched off at sea, so it misses the ship's hits on the
        // shared HP (IPlayerVitals). Read it again on landing. Not on the very first enable, when
        // PlayerHealth may not have set its HP yet: Start does that one.
        if (started) OnHealthChanged(health.Current, health.Max);
    }

    private void OnDisable()
    {
        if (health != null) health.HealthChanged -= OnHealthChanged;
    }

    // After every Awake, so PlayerHealth has set its starting HP.
    private void Start()
    {
        started = true;
        if (health != null) OnHealthChanged(health.Current, health.Max);
    }

    private void OnHealthChanged(float current, float max)
    {
        hpLabel = $"{Mathf.Max(0f, current):N0} / {max:N0}";
        float now = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (fill < 0f) trail = now;                                             // first reading: no trail
        else if (now < fill) trailHoldUntil = Time.unscaledTime + trailDelay;   // hit: the trail waits
        fill = now;
        if (trail < fill) trail = fill;                                         // healed: no trail
    }

    private void Update()
    {
        if (fill >= 0f && trail > fill && Time.unscaledTime >= trailHoldUntil)
            trail = Mathf.MoveTowards(trail, fill, trailSpeed * Time.unscaledDeltaTime);
    }

    private void OnGUI()
    {
        if (!show || health == null || fill < 0f || Event.current.type != EventType.Repaint) return;
        if (nameStyle == null)
        {
            nameStyle = PirateGUI.Label(font, TextAnchor.MiddleLeft, FontStyle.Bold, PirateGUI.Gold);
            hpStyle = PirateGUI.Label(font, TextAnchor.MiddleRight, FontStyle.Bold, PirateGUI.Parchment);
        }

        // Scaled like the canvas HUD (1080p reference), so small windows don't overlap the top bar.
        float s = PirateGUI.Scale;
        Rect box = new Rect(barRect.x * s, barRect.y * s, barRect.width * s, 64f * s);
        nameStyle.fontSize = Mathf.RoundToInt(17f * s);
        hpStyle.fontSize = Mathf.RoundToInt(14f * s);

        Color colour = Color.Lerp(lowFillColor, fillColor, fill);
        if (fill > 0f && fill <= lowHealthShare)
            colour = Color.Lerp(colour, PirateGUI.Parchment, (Mathf.Sin(Time.unscaledTime * 8f) + 1f) * 0.2f);   // low: pulse
        PirateGUI.HealthPanel(box, s, 14f * s, nameLabel, hpLabel, fill, trail, colour, trailColor, nameStyle, hpStyle);
    }
}
