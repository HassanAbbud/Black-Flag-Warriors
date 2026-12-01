using UnityEngine;

namespace Ahoy.Player
{
    // Zahim's HP bar in the top-left corner, plus a development-only lock-on marker.
    // The full HUD belongs to Presentation.
    public sealed class PlayerDebugHUD : MonoBehaviour
    {
        [SerializeField] PlayerHealth health;
        [SerializeField] LockOn lockOn;
        [SerializeField] bool show = true;

        [Header("HP Bar")]
        [SerializeField] Rect barRect = new Rect(20f, 20f, 300f, 26f);
        [SerializeField] Color backColor = new Color(0f, 0f, 0f, 0.6f);
        [SerializeField] Color fillColor = new Color(0.85f, 0.1f, 0.1f);
        [SerializeField] Color lowFillColor = new Color(0.45f, 0.02f, 0.02f);

        GUIStyle labelStyle;
        string hpLabel;   // rebuilt only when health changes, never per frame

        void OnEnable()
        {
            if (health != null) health.HealthChanged += OnHealthChanged;
        }

        // After every Awake, so PlayerHealth has set its starting HP.
        void Start()
        {
            if (health != null) OnHealthChanged(health.Current, health.Max);
        }

        void OnDisable()
        {
            if (health != null) health.HealthChanged -= OnHealthChanged;
        }

        void OnHealthChanged(float current, float max) => hpLabel = $"HP  {current:0} / {max:0}";

        void OnGUI()
        {
            if (!show) return;
            DrawHealthBar();
            if (Debug.isDebugBuild) DrawLockOnMarker();
        }

        void DrawHealthBar()
        {
            if (health == null) return;
            labelStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white },
            };

            float t = health.Max > 0f ? Mathf.Clamp01(health.Current / health.Max) : 0f;
            Color old = GUI.color;
            GUI.color = backColor;
            GUI.DrawTexture(barRect, Texture2D.whiteTexture);
            GUI.color = Color.Lerp(lowFillColor, fillColor, t);
            var fill = new Rect(barRect.x + 2f, barRect.y + 2f, (barRect.width - 4f) * t, barRect.height - 4f);
            GUI.DrawTexture(fill, Texture2D.whiteTexture);
            GUI.color = old;

            GUI.Label(barRect, hpLabel, labelStyle);
        }

        void DrawLockOnMarker()
        {
            if (lockOn == null || !lockOn.HasTarget || Camera.main == null) return;
            Vector3 screen = Camera.main.WorldToScreenPoint(lockOn.Target.position + Vector3.up * 2f);
            if (screen.z <= 0f) return;
            GUI.Label(new Rect(screen.x - 30f, Screen.height - screen.y - 10f, 60f, 20f), "[ ◆ ]");
        }
    }
}
