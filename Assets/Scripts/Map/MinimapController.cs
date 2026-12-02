using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MinimapController : MonoBehaviour
{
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
    public float switchGlideTime = 0.4f;   // (new) seconds the view glides when switching between player and ship

    [Header("Big Map")]
    public KeyCode bigMapKey = KeyCode.M;
    [Range(0.3f, 1f)] public float bigMapScreenFraction = 0.92f; // window side / shorter screen side
    public float transitionTime = 0.25f;   // open / close animation (seconds)
    public float bigMapIconScale = 1.5f;   // icon scale while the big map is open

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

    // (new) Follow state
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

    public static void Register(MinimapMarker m) { if (!markers.Contains(m)) markers.Add(m); }
    public static void Unregister(MinimapMarker m) { markers.Remove(m); }

    // ---------- Editor helpers ----------
    // Adds an entry with sensible defaults for every MarkerType that has none yet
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
            case MarkerType.PlayerShip: s.size = 60f; s.layer = 2; break;   // (new) the ship replaces the player icon, keep it on top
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

    // Checks the setup before anything runs. Returns false if the minimap cannot work.
    bool ValidateSetup()
    {
        bool ok = true;

        // Required references
        if (player == null) { Debug.LogError("[Minimap] Player is not assigned", this); ok = false; }
        if (mapWindow == null) { Debug.LogError("[Minimap] Map Window is not assigned", this); ok = false; }
        if (mapContent == null) { Debug.LogError("[Minimap] Map Content is not assigned", this); ok = false; }
        if (iconPrefab == null) { Debug.LogError("[Minimap] Icon Prefab is not assigned", this); ok = false; }

        // (new) The ship is optional, but ship mode cannot be followed without it
        if (playerShip == null)
            Debug.LogWarning("[Minimap] Player Ship is not assigned, the view will not follow the ship in ship mode", this);

        // Layer roots: exactly the three layers Low / Mid / High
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

        // Every marker type should have a style with a sprite
        foreach (MarkerType t in System.Enum.GetValues(typeof(MarkerType)))
        {
            if (!styleMap.TryGetValue(t, out var s))
                Debug.LogWarning("[Minimap] Styles has no entry for " + t +
                                 ", markers of this type use the fallback style. " +
                                 "Right click the component header > Fill Missing Styles.", this);
            else if (s.sprite == null)
                Debug.LogWarning("[Minimap] Style for " + t + " has no sprite, its icon will be blank", this);
        }

        if (!ok) return false;   // the checks below need valid references

        // The window must clip its children
        if (mapWindow.GetComponent<RectMask2D>() == null)
        {
            mapWindow.gameObject.AddComponent<RectMask2D>();
            Debug.LogWarning("[Minimap] Map Window had no RectMask2D, one was added at runtime. " +
                             "Add it in the Scene to make this permanent.", mapWindow);
        }

        // The icon layers must be inside the window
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

        // The map image must be inside the window, otherwise nothing clips it
        if (mapContent == mapWindow || !mapContent.IsChildOf(mapWindow))
        {
            Debug.LogWarning("[Minimap] Map Content is not inside Map Window, moving it. " +
                             "Fix the hierarchy in the Scene.", mapContent);
            mapContent.SetParent(mapWindow, false);
            mapContent.SetSiblingIndex(layerRoots[0].GetSiblingIndex());   // draw it below the icon layers
        }

        // The map image must be maskable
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
        if (!ValidateSetup()) { enabled = false; return; }   // stop here instead of throwing every frame

        originalSiblingIndex = mapWindow.GetSiblingIndex();

        // The map image is laid out so that 1 UI unit = 1 world meter
        mapContent.anchorMin = mapContent.anchorMax = new Vector2(0.5f, 0.5f);
        mapContent.pivot = new Vector2(0.5f, 0.5f);
        mapContent.sizeDelta = Vector2.one * worldSize;
        mapContent.localRotation = Quaternion.identity;   // the map never rotates

        // (new) Start on the first available target without any glide
        followTarget = null;
        followT = 1f;
        UpdateFollow();

        // Always start as the small map
        isBig = false;
        bigBlend = 0f;
        UpdateWindowLayout(0f);
    }

    void Update()
    {
        // If using the new Input System, remove this line and call ToggleBigMap() from an InputAction callback
        // The pad's View button opens the big map too (keyboard: bigMapKey).
        bool padMap = UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.selectButton.wasPressedThisFrame;
        if (Input.GetKeyDown(bigMapKey) || padMap) ToggleBigMap();

        // Open / close animation progress (unaffected by timeScale)
        bigBlend = Mathf.MoveTowards(bigBlend, isBig ? 1f : 0f,
                                     Time.unscaledDeltaTime / Mathf.Max(0.01f, transitionTime));

        // Put the window back to its original place in the UI order once fully closed
        if (raised && !isBig && bigBlend <= 0f)
        {
            mapWindow.SetSiblingIndex(originalSiblingIndex);
            raised = false;
        }
    }

    void LateUpdate()
    {
        float e = Mathf.SmoothStep(0f, 1f, bigBlend);   // eased progress

        UpdateWindowLayout(e);
        UpdateFollow();   // (new) decide whether the player or the ship is followed

        // Zoom (geometric interpolation feels even) and focus point
        viewRadius = smallRadius * Mathf.Pow(BigRadius / smallRadius, e);
        focus = Vector2.Lerp(followPos, worldCenter, e);   // (new) uses followPos instead of the player position
        iconScale = Mathf.Lerp(1f, bigMapIconScale, e);

        pixelsPerMeter = halfSize / viewRadius;

        UpdateMapContent();   // the map and the icons use the same WorldToWindow math
        UpdateIcons();
    }

    // ---------- Follow target (new) ----------
    // On foot: follow the player. While the player is disabled (ship mode): follow the ship.
    // If neither is active (for example during the switch), keep the current target.
    Transform ChooseTarget()
    {
        if (player != null && player.gameObject.activeInHierarchy) return player;
        if (playerShip != null && playerShip.gameObject.activeInHierarchy) return playerShip;
        return followTarget;
    }

    void UpdateFollow()
    {
        Transform want = ChooseTarget();

        // The target changed: glide from where the view currently is
        if (want != null && want != followTarget)
        {
            followFrom = followPos;
            followT = (followTarget == null) ? 1f : 0f;   // no glide for the very first target
            followTarget = want;
        }

        if (followTarget == null) return;   // nothing to follow yet (or it was destroyed)

        Vector2 targetPos = new Vector2(followTarget.position.x, followTarget.position.z);
        followT = Mathf.MoveTowards(followT, 1f, Time.unscaledDeltaTime / Mathf.Max(0.01f, switchGlideTime));

        // Exactly on the target once the glide is over, so normal following has no lag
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
            mapWindow.SetAsLastSibling();   // draw above the other HUD elements
            raised = true;
        }
    }

    // ---------- Window layout ----------
    // e = 0: small window in the screen corner, e = 1: big centered window
    void UpdateWindowLayout(float e)
    {
        var parent = (RectTransform)mapWindow.parent;
        float bigSide = Mathf.Min(parent.rect.width, parent.rect.height) * bigMapScreenFraction;
        Vector2 center = new Vector2(0.5f, 0.5f);

        // Offset from the screen corner (negative X / Y when anchored to the right / top)
        Vector2 smallPos = new Vector2(smallMargin.x * (1f - 2f * smallAnchor.x),
                                       smallMargin.y * (1f - 2f * smallAnchor.y));

        // Interpolate between the corner layout and a centered square
        mapWindow.anchorMin = Vector2.Lerp(smallAnchor, center, e);
        mapWindow.anchorMax = Vector2.Lerp(smallAnchor, center, e);
        mapWindow.pivot = Vector2.Lerp(smallAnchor, center, e);   // pivot in the same corner as the anchor
        mapWindow.sizeDelta = Vector2.one * Mathf.Lerp(smallWindowSize, bigSide, e);
        mapWindow.anchoredPosition = Vector2.Lerp(smallPos, Vector2.zero, e);

        // Computed instead of read back, so it is always up to date this frame
        halfSize = Mathf.Lerp(smallWindowSize, bigSide, e) * 0.5f;
    }

    // ---------- Coordinate conversion ----------
    // World position -> pixel position inside the window (window center = focus, north is up)
    Vector2 WorldToWindow(float worldX, float worldZ)
    {
        return new Vector2(worldX - focus.x, worldZ - focus.y) * pixelsPerMeter;
    }

    // ---------- Map image ----------
    void UpdateMapContent()
    {
        // The image pivot sits at the world center of the image,
        // so place that point where the world center appears in the window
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

            // Big map: hide the marker types that are switched off (enemies by default)
            if (isBig && !style.showInBigMap)
            {
                Release(m);
                continue;
            }

            Vector3 wp = m.transform.position;
            Vector2 p = WorldToWindow(wp.x, wp.z);   // pixels, window center is (0, 0)

            float maxAxis = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) / halfSize;
            bool outside = maxAxis > 1f;

            if (outside)
            {
                // Bases in battle stay visible at the edge even when out of view
                bool keep = m.clampToEdge || m.InBattle;
                if (!keep) { Release(m); continue; }
                p = p / (maxAxis * halfSize) * limit;   // clamp to the square edge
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

            // Only icons that follow the target's facing (the player arrow, the ship) rotate.
            // The sprite should point up (north) at zero rotation.
            if (m.rotateWithTarget)
                rt.localRotation = Quaternion.Euler(0, 0, -m.transform.eulerAngles.y);

            icon.Tick(m);
        }
    }

    MinimapIcon GetOrCreate(MinimapMarker m, MarkerStyle style)
    {
        if (active.TryGetValue(m, out var icon)) return icon;
        icon = pool.Count > 0 ? pool.Pop() : Instantiate(iconPrefab, layerRoots[0]);
        icon.gameObject.SetActive(true);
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
}




//----------------------------------------------------- previous version -----------------------------------------------------  

//using System.Collections.Generic;
//using UnityEngine;

//public class MinimapController : MonoBehaviour
//{
//    [Header("References")]
//    public Transform player;
//    public Camera minimapCamera;
//    public Transform gameplayCamera;       // main camera, used for rotation
//    public RectTransform iconRoot;         // root node for icons that fills the minimap
//    public RectTransform[] layerRoots;     // three layers: Low / Mid / High
//    public RectTransform northMark;        // optional
//    public MinimapIcon iconPrefab;
//    public Sprite[] iconSprites;           // sprites in the order of MarkerType

//    [Header("Small Map")]
//    public bool rotateWithCamera = true;   // whether the map rotates with the main camera
//    public float cameraHeight = 100f;
//    public float edgePadding = 12f;        // pixel padding when snapping to edges

//    [Header("Big Map")]
//    public KeyCode bigMapKey = KeyCode.M;
//    public float smallRadius = 60f;        // small map view radius (meters)
//    public float bigRadius = 300f;         // big map view radius (meters)
//    public float zoomSpeed = 8f;           // zoom smoothness, the higher the faster
//    public bool bigMapFixedNorth = false;  // whether to fix north in big map
//    public bool hideSoldiersInBigMap = true; // hide soldier icons in big map to avoid overcrowding

//    // current view radius (value during smooth transition)
//    float viewRadius;
//    float targetRadius;
//    bool isBig;
//    float halfSize;

//    static readonly List<MinimapMarker> markers = new List<MinimapMarker>();
//    readonly Dictionary<MinimapMarker, MinimapIcon> active = new Dictionary<MinimapMarker, MinimapIcon>();
//    readonly Stack<MinimapIcon> pool = new Stack<MinimapIcon>();
//    readonly List<MinimapMarker> toRelease = new List<MinimapMarker>();

//    // clear the static list when Domain Reload is disabled
//    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
//    static void ResetStatics() => markers.Clear();

//    public static void Register(MinimapMarker m) { if (!markers.Contains(m)) markers.Add(m); }
//    public static void Unregister(MinimapMarker m) { markers.Remove(m); }

//    void Start()
//    {
//        minimapCamera.orthographic = true;
//        viewRadius = smallRadius;
//        targetRadius = smallRadius;
//    }

//    void Update()
//    {
//        // If using the new Input System, remove this line and call ToggleBigMap() from an InputAction callback
//        if (Input.GetKeyDown(bigMapKey)) ToggleBigMap();

//        // Smoothly zoom the view (unaffected by timeScale)
//        viewRadius = Mathf.Lerp(viewRadius, targetRadius,
//                                1f - Mathf.Exp(-zoomSpeed * Time.unscaledDeltaTime));
//    }

//    void LateUpdate()
//    {
//        halfSize = iconRoot.rect.width * 0.5f;
//        UpdateCamera();
//        UpdateIcons();
//        UpdateNorthMark();
//    }

//    // ---------- Big map ----------
//    public void ToggleBigMap() => ApplyMode(!isBig);

//    void ApplyMode(bool big)
//    {
//        isBig = big;
//        targetRadius = big ? bigRadius : smallRadius;
//    }

//    // Map orientation: rotates with the camera, big map can optionally fix north
//    float Yaw => (rotateWithCamera && !(isBig && bigMapFixedNorth))
//                 ? gameplayCamera.eulerAngles.y : 0f;

//    // ---------- Camera ----------
//    void UpdateCamera()
//    {
//        // The orthographic size is the half side length, which matches the square view exactly
//        minimapCamera.orthographicSize = viewRadius;
//        minimapCamera.transform.position =
//            new Vector3(player.position.x, cameraHeight, player.position.z);
//        minimapCamera.transform.rotation = Quaternion.Euler(90f, Yaw, 0f);
//    }

//    // ---------- North Mark ----------
//    void UpdateNorthMark()
//    {
//        if (northMark == null) return;
//        float rad = Yaw * Mathf.Deg2Rad;
//        Vector2 dir = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad));
//        dir /= Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y));   // project onto the square edge
//        northMark.anchoredPosition = dir * (halfSize - 10f);
//    }

//    // ---------- Icons ----------
//    // 0 = Low, 1 = Mid, 2 = High
//    static int LayerOf(MinimapMarker m)
//    {
//        switch (m.type)
//        {
//            case MarkerType.Player:
//                return 2;                          // player on the top layer

//            case MarkerType.Base:
//                return m.InBattle ? 2 : 1;         // bases in battle are brought to the top

//            case MarkerType.Boss:
//            case MarkerType.Neutral:
//            case MarkerType.Objective:
//                return 1;                          // middle layer

//            default:                               // Ally, Enemy
//                return 0;                          // bottom layer (soldiers)
//        }
//    }

//    void UpdateIcons()
//    {
//        // Recycle icons whose markers have been unregistered
//        toRelease.Clear();
//        foreach (var kv in active)
//            if (kv.Key == null || !kv.Key.isActiveAndEnabled) toRelease.Add(kv.Key);
//        foreach (var m in toRelease) Release(m);

//        Quaternion inv = Quaternion.Euler(0, -Yaw, 0);
//        float limit = halfSize - edgePadding;

//        foreach (var m in markers)
//        {
//            // Hide soldier icons in the big map
//            if (isBig && hideSoldiersInBigMap &&
//                (m.type == MarkerType.Enemy || m.type == MarkerType.Ally))
//            {
//                Release(m);
//                continue;
//            }

//            Vector3 offset = m.transform.position - player.position;
//            offset.y = 0;
//            Vector3 local = inv * offset;
//            Vector2 p = new Vector2(local.x, local.z) / viewRadius;   // normalized to [-1, 1]

//            float maxAxis = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y));
//            bool outside = maxAxis > 1f;

//            if (outside)
//            {
//                // Bases in battle stay visible at the edge even when out of view
//                bool keep = m.clampToEdge || m.InBattle;
//                if (!keep) { Release(m); continue; }
//                p /= maxAxis;                                          // clamp to the square edge
//            }

//            MinimapIcon icon = GetOrCreate(m);

//            int layer = LayerOf(m);
//            if (icon.transform.parent != layerRoots[layer])
//            {
//                icon.transform.SetParent(layerRoots[layer], false);
//                if (m.type == MarkerType.Boss) icon.transform.SetAsLastSibling();
//            }

//            var rt = (RectTransform)icon.transform;
//            rt.anchoredPosition = outside ? p * limit : p * halfSize;

//            if (m.rotateWithTarget)
//                rt.localRotation = Quaternion.Euler(0, 0, -(m.transform.eulerAngles.y - Yaw));

//            icon.Tick(m);
//        }
//    }

//    MinimapIcon GetOrCreate(MinimapMarker m)
//    {
//        if (active.TryGetValue(m, out var icon)) return icon;
//        icon = pool.Count > 0 ? pool.Pop() : Instantiate(iconPrefab, layerRoots[0]);
//        icon.gameObject.SetActive(true);
//        icon.Bind(m, iconSprites[(int)m.type]);
//        active[m] = icon;
//        return icon;
//    }

//    void Release(MinimapMarker m)
//    {
//        if (m == null || !active.TryGetValue(m, out var icon)) return;
//        icon.gameObject.SetActive(false);
//        pool.Push(icon);
//        active.Remove(m);
//    }
//}