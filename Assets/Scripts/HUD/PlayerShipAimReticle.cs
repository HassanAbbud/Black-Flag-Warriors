using Ahoy.Ships;
using UnityEngine;
using PlayMode = Ahoy.Core.PlayMode;

// The ship's aiming cursor: a reticle where a cannonball fired now would end (a hull, the shore, or the sea).
// Only while Zahim is sailing (PlayModeSwitcher.ModeChanged, Code Patterns 2.5) and the ship is
// afloat; gone on foot. Mouse and right stick both aim by turning the camera, so there is no
// device to read here: the cannon works out where the ball ends (PlayerShipCannonController.TryPredictImpact)
// and this only puts it on screen. Dimmed while the cannon reloads. Drawn in the pirate look from
// OnGUI like the other HUD pieces, so it needs no Canvas.
// Runs after the default order so its LateUpdate sees this frame's camera (CameraController moves
// it and CameraZoom sets its field of view, both in LateUpdate); otherwise it lags a frame and shakes.
[DefaultExecutionOrder(100)]
public sealed class PlayerShipAimReticle : MonoBehaviour
{
    [Tooltip("Says when Zahim is at sea, and which object is the ship.")]
    [SerializeField] private PlayModeSwitcher switcher;
    [Tooltip("Camera the reticle is placed through. Uses the MainCamera-tagged camera if left empty.")]
    [SerializeField] private Camera view;
    [Tooltip("Reticle diameter at 1080p, pixels; scales with the screen (PirateGUI.Scale).")]
    [SerializeField] private float size = 46f;
    [SerializeField] private Color color = PirateGUI.Parchment;
    [Tooltip("Dark rim around every stroke so the reticle reads on bright water and foam.")]
    [SerializeField] private Color outlineColor = new Color(0.14f, 0.08f, 0.04f, 0.85f);
    [Tooltip("Opacity while the cannon reloads.")]
    [Range(0f, 1f)] [SerializeField] private float reloadingAlpha = 0.4f;
    [Tooltip("How fast it fades in on boarding and out on landing, per second.")]
    [SerializeField] private float fadeSpeed = 6f;

    private const int RingTextureSize = 64;

    private PlayerShipController ship;
    private PlayerShipCannonController cannon;
    private bool atSea;
    private bool onScreen;
    private Vector2 guiPoint;   // the splash point in GUI pixels (top-left origin)
    private float alpha;        // fade for boarding and landing
    private float loadAlpha = 1f;
    private Texture2D ring, ringOutline;

    private void Awake()
    {
        Debug.Assert(switcher != null, "PlayerShipAimReticle: assign the PlayModeSwitcher", this);
        if (switcher != null && switcher.Ship != null)
        {
            ship = switcher.Ship.GetComponent<PlayerShipController>();
            cannon = switcher.Ship.GetComponentInChildren<PlayerShipCannonController>(true);
        }
        Debug.Assert(ship != null && cannon != null, "PlayerShipAimReticle: the switcher's ship needs a PlayerShipController and a PlayerShipCannonController", this);
        if (view == null)
            view = Camera.main;
    }

    private void OnEnable()
    {
        if (switcher == null) return;
        switcher.ModeChanged += OnModeChanged;
        atSea = switcher.Mode == PlayMode.Ship;
    }

    private void OnDisable()
    {
        if (switcher != null) switcher.ModeChanged -= OnModeChanged;
    }

    private void OnDestroy()
    {
        if (ring != null) Destroy(ring);
        if (ringOutline != null) Destroy(ringOutline);
    }

    private void OnModeChanged(PlayMode mode) => atSea = mode == PlayMode.Ship;

    // LateUpdate: after the ship has moved, the camera has turned and the cannon has aimed this frame.
    private void LateUpdate()
    {
        bool show = atSea && ship != null && ship.IsAlive;
        alpha = Mathf.MoveTowards(alpha, show ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);
        onScreen = false;
        if (alpha <= 0f || view == null || cannon == null || !cannon.TryPredictImpact(out Vector3 splash))
            return;

        Vector3 screen = view.WorldToScreenPoint(splash);
        onScreen = screen.z > 0f;   // behind the camera: nothing to point at
        guiPoint = new Vector2(screen.x, Screen.height - screen.y);
        loadAlpha = Mathf.MoveTowards(loadAlpha, cannon.IsLoaded ? 1f : reloadingAlpha, fadeSpeed * Time.deltaTime);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !onScreen || alpha <= 0.01f) return;
        if (ring == null)
        {
            ring = MakeRing(0.36f);
            ringOutline = MakeRing(0.56f);
        }

        float s = PirateGUI.Scale;
        float d = size * s;
        float stroke = Mathf.Max(2f, 3f * s);
        float rim = Mathf.Max(1f, 1.5f * s);

        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alpha * loadAlpha);
        DrawShape(d, stroke + rim * 2f, outlineColor, ringOutline, rim);
        DrawShape(d, stroke, color, ring, 0f);
        GUI.color = old;
    }

    // One pass of the reticle: a ring, four ticks pointing in at the centre, and a centre dot.
    // grow widens every stroke so the outline pass sits just outside the colour pass.
    private void DrawShape(float d, float stroke, Color tint, Texture2D ringTexture, float grow)
    {
        Vector2 c = guiPoint;
        float ringSize = d + grow * 2f;
        Color old = GUI.color;
        GUI.color = old * tint;
        GUI.DrawTexture(new Rect(c.x - ringSize * 0.5f, c.y - ringSize * 0.5f, ringSize, ringSize), ringTexture);
        GUI.color = old;

        float half = d * 0.5f;
        float tick = d * 0.3f + grow * 2f;           // from just outside the ring, inward
        float outer = half + d * 0.12f + grow;
        PirateGUI.Fill(new Rect(c.x - stroke * 0.5f, c.y - outer, stroke, tick), tint);            // top
        PirateGUI.Fill(new Rect(c.x - stroke * 0.5f, c.y + outer - tick, stroke, tick), tint);     // bottom
        PirateGUI.Fill(new Rect(c.x - outer, c.y - stroke * 0.5f, tick, stroke), tint);            // left
        PirateGUI.Fill(new Rect(c.x + outer - tick, c.y - stroke * 0.5f, tick, stroke), tint);     // right

        float dot = stroke * 1.4f;
        PirateGUI.Fill(new Rect(c.x - dot * 0.5f, c.y - dot * 0.5f, dot, dot), tint);
    }

    // A white anti-aliased ring; thickness is its share of the radius. Made once, tinted by GUI.color.
    private static Texture2D MakeRing(float thickness)
    {
        var tex = new Texture2D(RingTextureSize, RingTextureSize, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color[RingTextureSize * RingTextureSize];
        float half = RingTextureSize * 0.5f;
        float outer = half - 1f;
        float inner = outer * (1f - thickness * 0.5f);
        for (int y = 0; y < RingTextureSize; y++)
        {
            for (int x = 0; x < RingTextureSize; x++)
            {
                float dx = x + 0.5f - half, dy = y + 0.5f - half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(outer - r + 0.5f) * Mathf.Clamp01(r - inner + 0.5f);
                pixels[y * RingTextureSize + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }
}
