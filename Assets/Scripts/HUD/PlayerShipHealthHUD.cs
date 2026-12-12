using Ahoy.Ships;
using UnityEngine;
using PlayMode = Ahoy.Core.PlayMode;

// The player ship's HP bar, top left, only while Zahim is sailing. On foot Zahim's own bar
// (PlayerHealthHUD) sits in the same spot; his object is switched off at sea, so the two never
// overlap. Same look as the boss and Zahim bars (PirateGUI.HealthPanel). Listens to
// PlayerShipController.HealthChanged (Code Patterns 2.5); the text is rebuilt only then.
public sealed class PlayerShipHealthHUD : MonoBehaviour
{
    [Tooltip("Says when Zahim is at sea, and which object is the ship.")]
    [SerializeField] private PlayModeSwitcher switcher;
    [Tooltip("Optional. Drag a TTF/OTF font here for a custom look (the other HUD pieces use the project font).")]
    [SerializeField] private Font font;
    [Tooltip("Name over the bar.")]
    [SerializeField] private string shipName = "Ship";
    [Tooltip("Panel position and size at 1080p, pixels; scales with the screen (PirateGUI.Scale). Matches Zahim's bar.")]
    [SerializeField] private Rect panel = new Rect(20f, 20f, 300f, 64f);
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

    private PlayerShipController ship;
    private GUIStyle nameStyle, hpStyle;
    private string nameLabel, hpLabel;
    private float fill = -1f, trail, trailHoldUntil;

    private void Awake()
    {
        Debug.Assert(switcher != null, "PlayerShipHealthHUD: assign the PlayModeSwitcher", this);
        if (switcher != null && switcher.Ship != null)
            ship = switcher.Ship.GetComponent<PlayerShipController>();
        Debug.Assert(ship != null, "PlayerShipHealthHUD: the switcher's ship has no PlayerShipController", this);
        nameLabel = string.IsNullOrEmpty(shipName) ? "" : shipName.ToUpperInvariant();
    }

    private void OnEnable()
    {
        if (ship != null) ship.HealthChanged += OnHealthChanged;
    }

    private void OnDisable()
    {
        if (ship != null) ship.HealthChanged -= OnHealthChanged;
    }

    // After every Awake, so the ship has its starting HP before the first boarding announces it.
    private void Start()
    {
        if (ship != null) OnHealthChanged(ship.CurrentHealth, ship.MaxHealth);
    }

    private bool AtSea => switcher != null && ship != null && switcher.Mode == PlayMode.Ship;

    private void OnHealthChanged(int current, int max)
    {
        int hp = Mathf.Max(0, current);
        max = Mathf.Max(1, max);
        hpLabel = $"{hp:N0} / {max:N0}";
        float now = Mathf.Clamp01(hp / (float)max);
        if (fill < 0f) trail = now;                                             // first reading
        else if (now < fill) trailHoldUntil = Time.unscaledTime + trailDelay;   // hit: the trail waits
        fill = now;
        if (trail < fill) trail = fill;                                         // repaired: no trail
    }

    private void Update()
    {
        if (fill >= 0f && trail > fill && Time.unscaledTime >= trailHoldUntil)
            trail = Mathf.MoveTowards(trail, fill, trailSpeed * Time.unscaledDeltaTime);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !AtSea || fill < 0f) return;
        if (nameStyle == null)
        {
            nameStyle = PirateGUI.Label(font, TextAnchor.MiddleLeft, FontStyle.Bold, PirateGUI.Gold);
            hpStyle = PirateGUI.Label(font, TextAnchor.MiddleRight, FontStyle.Bold, PirateGUI.Parchment);
        }

        float s = PirateGUI.Scale;
        Rect box = new Rect(panel.x * s, panel.y * s, panel.width * s, panel.height * s);
        nameStyle.fontSize = Mathf.RoundToInt(17f * s);
        hpStyle.fontSize = Mathf.RoundToInt(14f * s);

        Color colour = Color.Lerp(lowFillColor, fillColor, fill);
        if (fill > 0f && fill <= lowHealthShare)
            colour = Color.Lerp(colour, PirateGUI.Parchment, (Mathf.Sin(Time.unscaledTime * 8f) + 1f) * 0.2f);   // low: pulse
        PirateGUI.HealthPanel(box, s, 14f * s, nameLabel, hpLabel, fill, trail, colour, trailColor, nameStyle, hpStyle);
    }
}
