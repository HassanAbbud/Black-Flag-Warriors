using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MinimapController : MonoBehaviour
{
    static MinimapController instance;
    void Awake()
    {
        instance = this;
        // Guide markers that registered before this Awake missed the queue; add them now.
        foreach (var m in markers)
            if (m != null && m.isGuideTarget) AddToGuideQueue(m);
    }
    void OnDestroy() { if (instance == this) instance = null; }

    // One entry per marker type: icon, size, layer and big map visibility
    [System.Serializable]
    public class MarkerStyle
    {
        public MarkerType type;
        public Sprite sprite;
        public float size = 10f;              // icon size in pixels
        [Range(0, 2)] public int layer = 1;   // 0 = Low, 1 = Mid, 2 = High
        public bool showInBigMap = true;
    }

    [Header("References")]
    public Transform player;               // on-foot character
    public Transform playerShip;           // ship mode: the view follows the ship while the player is disabled
    public RectTransform mapWindow;        // the object that has RectMask2D (its layout is driven by this script)
    public RectTransform mapContent;       // RawImage that shows the 2D map image
    public RectTransform[] layerRoots;     // three layers: Low / Mid / High
    public MinimapIcon iconPrefab;

    [Header("Marker Styles (one entry per MarkerType)")]
    public MarkerStyle[] styles;           // right click the component header > Fill Missing Styles

    [Header("Map Area (must match the area the image was made for)")]
    public Vector2 worldCenter = Vector2.zero;   // world XZ center of the image
    public float worldSize = 1000f;              // side length of the image area (meters)

    [Header("Small Map Window (driven by code, no need to set it in the Scene)")]
    public float smallWindowSize = 450f;                  // square side in canvas pixels
    public Vector2 smallAnchor = new Vector2(1f, 1f);     // (1,1) top-right, (0,1) top-left, (1,0) bottom-right, (0,0) bottom-left
    public Vector2 smallMargin = new Vector2(20f, 20f);   // distance from the screen corner

    [Header("Small Map View")]
    public float smallRadius = 100f;       // view radius around the followed target (meters)
    public float edgePadding = 12f;        // pixel padding when snapping to edges
    public float switchGlideTime = 0.4f;   // seconds the view glides when switching between player and ship

    [Header("Big Map")]
    public KeyCode bigMapKey = KeyCode.M;
    [Range(0.3f, 1f)] public float bigMapScreenFraction = 0.92f; // window side / shorter screen side
    public float transitionTime = 0.25f;   // open / close animation (seconds)
    public float bigMapIconScale = 1.5f;   // icon scale while the big map is open

    // ----------------------------------- Sequential Guide -----------------------------------
    [Header("Sequential Guide (Portal / Boss)")]
    [Tooltip("Blink speed of the current guide target (pulses per second)")]
    public float guideBlinkSpeed = 3f;
    [Tooltip("Minimum alpha while blinking")]
    [Range(0f, 1f)] public float guideBlinkMinAlpha = 0.15f;
    [Tooltip("Optional scale pulse amount (0 = no pulse)")]
    public float guideScalePulse = 0.25f;

    readonly List<MinimapMarker> guideQueue = new List<MinimapMarker>();
    MinimapMarker currentGuide;

    public static MinimapMarker CurrentGuide => instance != null ? instance.currentGuide : null;
    public static event System.Action<MinimapMarker> OnGuideChanged;
    // ----------------------------------- End of Sequential Guide -----------------------------------

    // Whole map fits the square window exactly
    float BigRadius => worldSize * 0.5f;

    // Style lookup
    readonly Dictionary<MarkerType, MarkerStyle> styleMap = new Dictionary<MarkerType, MarkerStyle>();
    readonly MarkerStyle fallbackStyle = new MarkerStyle();   // used when a type has no entry

    int originalSiblingIndex;
    bool raised;

    // State
    bool isBig;
    float bigBlend;        // 0 = small map, 1 = big map (linear progress)
    float viewRadius;
    Vector2 focus;         // world XZ shown at the window center

    // Follow state
    Transform followTarget;   // the transform the small map currently follows
    Vector2 followPos;        // world XZ the view is centered on (before the big map blend)
    Vector2 followFrom;       // where the glide started
    float followT = 1f;       // glide progress, 1 = arrived

    // Per-frame values shared by the map and the icons
    float halfSize;        // half of the window width in pixels
    float pixelsPerMeter;  // window pixels per world meter
    float iconScale;

    static readonly List<MinimapMarker> markers = new List<MinimapMarker>();
    readonly Dictionary<MinimapMarker, MinimapIcon> active = new Dictionary<MinimapMarker, MinimapIcon>();
    readonly Stack<MinimapIcon> pool = new Stack<MinimapIcon>();
    readonly List<MinimapMarker> toRelease = new List<MinimapMarker>();

    // Clear the static list when Domain Reload is disabled
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => markers.Clear();

    public static void Register(MinimapMarker m)
    {
        if (!markers.Contains(m)) markers.Add(m);
        if (m.isGuideTarget && instance != null) instance.AddToGuideQueue(m);
    }

    public static void Unregister(MinimapMarker m)
    {
        markers.Remove(m);
        if (instance != null)
        {
            if (instance.guideQueue.Remove(m))
                instance.RefreshCurrentGuide();
        }
    }

    // ---------- Editor helpers ----------
    [ContextMenu("Fill Missing Styles")]
    void FillMissingStyles()
    {
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "Fill Minimap Styles");
#endif
        var list = new List<MarkerStyle>(styles ?? new MarkerStyle[0]);
        foreach (MarkerType t in System.Enum.GetValues(typeof(MarkerType)))
            if (!list.Exists(s => s.type == t)) list.Add(DefaultStyle(t));
        styles = list.ToArray();
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    void Reset() => FillMissingStyles();   // runs when the component is added

    static MarkerStyle DefaultStyle(MarkerType t)
    {
        var s = new MarkerStyle { type = t };
        switch (t)
        {
            case MarkerType.Player: s.size = 60f; s.layer = 2; break;
            case MarkerType.PlayerShip: s.size = 60f; s.layer = 2; break;
            case MarkerType.Ally: s.size = 10f; s.layer = 0; break;
            case MarkerType.Enemy: s.size = 10f; s.layer = 0; s.showInBigMap = false; break;
            case MarkerType.Boss: s.size = 30f; s.layer = 1; s.showInBigMap = false; break;
            case MarkerType.Neutral: s.size = 20f; s.layer = 1; break;
            case MarkerType.Base: s.size = 30f; s.layer = 1; break;
            case MarkerType.Objective: s.size = 30f; s.layer = 1; break;
            default: s.size = 60f; s.layer = 1; break;   // Block, Tower, Portal, Dock
        }
        return s;
    }

    // ---------- Setup ----------
    void BuildStyleMap()
    {
        styleMap.Clear();
        if (styles == null) return;
        foreach (var s in styles)
        {
            if (styleMap.ContainsKey(s.type))
                Debug.LogWarning("[Minimap] Styles has more than one entry for " + s.type +
                                 ", the last one is used", this);
            styleMap[s.type] = s;
        }
    }

    MarkerStyle StyleOf(MarkerType t)
    {
        return styleMap.TryGetValue(t, out var s) ? s : fallbackStyle;
    }

    bool ValidateSetup()
    {
        bool ok = true;

        if (player == null) { Debug.LogError("[Minimap] Player is not assigned", this); ok = false; }
        if (mapWindow == null) { Debug.LogError("[Minimap] Map Window is not assigned", this); ok = false; }
        if (mapContent == null) { Debug.LogError("[Minimap] Map Content is not assigned", this); ok = false; }
        if (iconPrefab == null) { Debug.LogError("[Minimap] Icon Prefab is not assigned", this); ok = false; }

        if (playerShip == null)
            Debug.LogWarning("[Minimap] Player Ship is not assigned, the view will not follow the ship in ship mode", this);

        if (layerRoots == null || layerRoots.Length < 3)
        {
            Debug.LogError("[Minimap] Layer Roots needs 3 elements (Low, Mid, High), now " +
                           (layerRoots == null ? 0 : layerRoots.Length), this);
            ok = false;
        }
        else
        {
            for (int i = 0; i < 3; i++)
                if (layerRoots[i] == null)
                {
                    Debug.LogError("[Minimap] Layer Roots element " + i + " is empty", this);
                    ok = false;
                }
        }

        foreach (MarkerType t in System.Enum.GetValues(typeof(MarkerType)))
        {
            if (!styleMap.TryGetValue(t, out var s))
                Debug.LogWarning("[Minimap] Styles has no entry for " + t +
                                 ", markers of this type use the fallback style. " +
                                 "Right click the component header > Fill Missing Styles.", this);
            else if (s.sprite == null)
                Debug.LogWarning("[Minimap] Style for " + t + " has no sprite, its icon will be blank", this);
        }

        if (!ok) return false;

        if (mapWindow.GetComponent<RectMask2D>() == null)
        {
            mapWindow.gameObject.AddComponent<RectMask2D>();
            Debug.LogWarning("[Minimap] Map Window had no RectMask2D, one was added at runtime. " +
                             "Add it in the Scene to make this permanent.", mapWindow);
        }

        foreach (var layer in layerRoots)
        {
            if (layer == mapWindow) { Debug.LogError("[Minimap] A layer root is the same object as Map Window", layer); return false; }
            if (!layer.IsChildOf(mapWindow))
            {
                Debug.LogWarning("[Minimap] " + layer.name + " is not inside Map Window, moving it. " +
                                 "Fix the hierarchy in the Scene.", layer);
                layer.SetParent(mapWindow, false);
                layer.anchorMin = Vector2.zero;
                layer.anchorMax = Vector2.one;
                layer.offsetMin = layer.offsetMax = Vector2.zero;
                layer.pivot = new Vector2(0.5f, 0.5f);
            }
        }

        if (mapContent == mapWindow || !mapContent.IsChildOf(mapWindow))
        {
            Debug.LogWarning("[Minimap] Map Content is not inside Map Window, moving it. " +
                             "Fix the hierarchy in the Scene.", mapContent);
            mapContent.SetParent(mapWindow, false);
            mapContent.SetSiblingIndex(layerRoots[0].GetSiblingIndex());
        }

        var graphic = mapContent.GetComponent<MaskableGraphic>();
        if (graphic != null && !graphic.maskable)
        {
            graphic.maskable = true;
            Debug.LogWarning("[Minimap] Map Content was not Maskable, fixed at runtime.", mapContent);
        }

        return true;
    }

    // ---------- Lifecycle ----------
    void Start()
    {
        BuildStyleMap();
        if (!ValidateSetup()) { enabled = false; return; }

        originalSiblingIndex = mapWindow.GetSiblingIndex();

        mapContent.anchorMin = mapContent.anchorMax = new Vector2(0.5f, 0.5f);
        mapContent.pivot = new Vector2(0.5f, 0.5f);
        mapContent.sizeDelta = Vector2.one * worldSize;
        mapContent.localRotation = Quaternion.identity;

        followTarget = null;
        followT = 1f;
        UpdateFollow();

        isBig = false;
        bigBlend = 0f;
        UpdateWindowLayout(0f);
    }

    void Update()
    {
        // The pad's View button opens the big map too (keyboard: bigMapKey).
        bool padMap = UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.selectButton.wasPressedThisFrame;
        if (Input.GetKeyDown(bigMapKey) || padMap) ToggleBigMap();

        bigBlend = Mathf.MoveTowards(bigBlend, isBig ? 1f : 0f,
                                     Time.unscaledDeltaTime / Mathf.Max(0.01f, transitionTime));

        if (raised && !isBig && bigBlend <= 0f)
        {
            mapWindow.SetSiblingIndex(originalSiblingIndex);
            raised = false;
        }
    }

    void LateUpdate()
    {
        float e = Mathf.SmoothStep(0f, 1f, bigBlend);

        UpdateWindowLayout(e);
        UpdateFollow();

        viewRadius = smallRadius * Mathf.Pow(BigRadius / smallRadius, e);
        focus = Vector2.Lerp(followPos, worldCenter, e);
        iconScale = Mathf.Lerp(1f, bigMapIconScale, e);

        pixelsPerMeter = halfSize / viewRadius;

        UpdateMapContent();
        UpdateIcons();
    }

    // ---------- Follow target ----------
    Transform ChooseTarget()
    {
        if (player != null && player.gameObject.activeInHierarchy) return player;
        if (playerShip != null && playerShip.gameObject.activeInHierarchy) return playerShip;
        return followTarget;
    }

    void UpdateFollow()
    {
        Transform want = ChooseTarget();

        if (want != null && want != followTarget)
        {
            followFrom = followPos;
            followT = (followTarget == null) ? 1f : 0f;
            followTarget = want;
        }

        if (followTarget == null) return;

        Vector2 targetPos = new Vector2(followTarget.position.x, followTarget.position.z);
        followT = Mathf.MoveTowards(followT, 1f, Time.unscaledDeltaTime / Mathf.Max(0.01f, switchGlideTime));

        followPos = followT >= 1f
            ? targetPos
            : Vector2.Lerp(followFrom, targetPos, Mathf.SmoothStep(0f, 1f, followT));
    }

    // ---------- Big map ----------
    public void ToggleBigMap()
    {
        isBig = !isBig;
        if (isBig && !raised)
        {
            mapWindow.SetAsLastSibling();
            raised = true;
        }
    }

    // ---------- Window layout ----------
    void UpdateWindowLayout(float e)
    {
        var parent = (RectTransform)mapWindow.parent;
        float bigSide = Mathf.Min(parent.rect.width, parent.rect.height) * bigMapScreenFraction;
        Vector2 center = new Vector2(0.5f, 0.5f);

        Vector2 smallPos = new Vector2(smallMargin.x * (1f - 2f * smallAnchor.x),
                                       smallMargin.y * (1f - 2f * smallAnchor.y));

        mapWindow.anchorMin = Vector2.Lerp(smallAnchor, center, e);
        mapWindow.anchorMax = Vector2.Lerp(smallAnchor, center, e);
        mapWindow.pivot = Vector2.Lerp(smallAnchor, center, e);
        mapWindow.sizeDelta = Vector2.one * Mathf.Lerp(smallWindowSize, bigSide, e);
        mapWindow.anchoredPosition = Vector2.Lerp(smallPos, Vector2.zero, e);

        halfSize = Mathf.Lerp(smallWindowSize, bigSide, e) * 0.5f;
    }

    // ---------- Coordinate conversion ----------
    Vector2 WorldToWindow(float worldX, float worldZ)
    {
        return new Vector2(worldX - focus.x, worldZ - focus.y) * pixelsPerMeter;
    }

    // ---------- Map image ----------
    void UpdateMapContent()
    {
        mapContent.anchoredPosition = WorldToWindow(worldCenter.x, worldCenter.y);
        mapContent.localScale = Vector3.one * pixelsPerMeter;
    }

    // ---------- Icons ----------
    void UpdateIcons()
    {
        // Recycle icons whose markers have been unregistered
        toRelease.Clear();
        foreach (var kv in active)
            if (kv.Key == null || !kv.Key.isActiveAndEnabled) toRelease.Add(kv.Key);
        foreach (var m in toRelease) Release(m);

        float limit = halfSize - edgePadding;

        foreach (var m in markers)
        {
            MarkerStyle style = StyleOf(m.type);

            // Big map: hide the marker types that are switched off
            if (isBig && !style.showInBigMap)
            {
                Release(m);
                continue;
            }

            Vector3 wp = m.transform.position;
            Vector2 p = WorldToWindow(wp.x, wp.z);

            float maxAxis = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) / halfSize;
            bool outside = maxAxis > 1f;

            if (outside)
            {
                bool keep = m.clampToEdge || m.InBattle;
                if (!keep) { Release(m); continue; }
                p = p / (maxAxis * halfSize) * limit;
            }

            MinimapIcon icon = GetOrCreate(m, style);

            // Markers in battle are brought to the top layer
            int layer = m.InBattle ? 2 : Mathf.Clamp(style.layer, 0, 2);
            if (icon.transform.parent != layerRoots[layer])
            {
                icon.transform.SetParent(layerRoots[layer], false);
                if (m.type == MarkerType.Boss) icon.transform.SetAsLastSibling();
            }

            var rt = (RectTransform)icon.transform;
            rt.anchoredPosition = p;
            rt.sizeDelta = Vector2.one * (style.size * iconScale);

            if (m.rotateWithTarget)
                rt.localRotation = Quaternion.Euler(0, 0, -m.transform.eulerAngles.y);

            // Tell the icon whether it is the current guide target.
            // The icon handles blink priority internally (guide alpha + battle RGB coexist).
            icon.SetGuide(m == currentGuide);

            icon.Tick(m);
        }
    }

    MinimapIcon GetOrCreate(MinimapMarker m, MarkerStyle style)
    {
        if (active.TryGetValue(m, out var icon)) return icon;
        icon = pool.Count > 0 ? pool.Pop() : Instantiate(iconPrefab, layerRoots[0]);
        icon.gameObject.SetActive(true);

        // Push guide blink parameters to the icon (configured centrally on the controller)
        icon.guideBlinkSpeed = guideBlinkSpeed;
        icon.guideMinAlpha = guideBlinkMinAlpha;
        icon.guideScalePulse = guideScalePulse;

        icon.Bind(m, style.sprite);
        active[m] = icon;
        return icon;
    }

    void Release(MinimapMarker m)
    {
        if (!active.TryGetValue(m, out var icon)) return;
        icon.gameObject.SetActive(false);
        pool.Push(icon);
        active.Remove(m);
    }

    // -------------------------------------------------- Guide queue --------------------------------------------------
    public static void RegisterGuide(MinimapMarker m)
    {
        if (m == null) return;
        m.isGuideTarget = true;
        if (instance == null) return;
        instance.AddToGuideQueue(m);
    }

    public static void UnregisterGuide(MinimapMarker m)
    {
        if (instance == null) return;
        instance.guideQueue.Remove(m);
        instance.RefreshCurrentGuide();
    }

    public static void ClearGuides()
    {
        if (instance == null) return;
        instance.guideQueue.Clear();
        instance.RefreshCurrentGuide();
    }

    void AddToGuideQueue(MinimapMarker m)
    {
        if (m == null || guideQueue.Contains(m)) return;
        guideQueue.Add(m);
        // Stable-ish sort by guideOrder; ties keep insertion order because List.Sort is not stable,
        // so give each target a unique guideOrder if exact order matters.
        guideQueue.Sort((a, b) => a.guideOrder.CompareTo(b.guideOrder));
        RefreshCurrentGuide();
    }

    void RefreshCurrentGuide()
    {
        guideQueue.RemoveAll(m => m == null || !m.isActiveAndEnabled);
        var next = guideQueue.Count > 0 ? guideQueue[0] : null;
        if (next == currentGuide) return;
        currentGuide = next;
        OnGuideChanged?.Invoke(currentGuide);
    }
    // -------------------------------------------------- End of guide queue --------------------------------------------------
}