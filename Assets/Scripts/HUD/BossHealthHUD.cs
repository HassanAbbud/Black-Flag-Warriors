using Ahoy.Core;
using UnityEngine;

// The boss's name and health bar along the bottom of the screen, while a boss fights Zahim or his
// ship: a land guardian or giant, the sea dragon, or a boss warship (BattleContext.Bosses).
// It appears when the boss engages (he came inside its range), follows the fight, and fades out
// when the boss gives up or a moment after it dies. A pale trail behind the red fill shows the
// last chunk of damage. Pirate look from PirateGUI, like QuestHUD.
public sealed class BossHealthHUD : MonoBehaviour
{
    [Tooltip("Optional. Drag a TTF/OTF font here for a custom look (the other HUD pieces use the project font).")]
    [SerializeField] private Font font;
    [Tooltip("Panel width at 1080p, pixels. Scales with the screen (PirateGUI.Scale).")]
    [SerializeField] private float width = 640f;
    [Tooltip("Gap between the panel and the bottom of the screen at 1080p, pixels.")]
    [SerializeField] private float bottomMargin = 36f;
    [Tooltip("Seconds the emptied bar stays up after the boss dies.")]
    [SerializeField] private float lingerSeconds = 1.5f;
    [Tooltip("Seconds to fade in or out.")]
    [SerializeField] private float fadeSeconds = 0.25f;
    [Tooltip("Seconds the damage trail waits before it catches up with the fill.")]
    [SerializeField] private float trailDelay = 0.5f;
    [Tooltip("Share of the bar per second the damage trail drains at.")]
    [SerializeField] private float trailSpeed = 0.6f;
    [SerializeField] private Color fillColor = new Color(0.78f, 0.13f, 0.10f, 1f);
    [SerializeField] private Color trailColor = new Color(0.98f, 0.86f, 0.6f, 0.85f);

    private IBossHealth shown;
    private string shownName;
    private float fill, trail, trailHoldUntil;
    private float alpha;
    private float hideAt = -1f;   // > 0 while a dead boss's bar lingers
    private string hpText;
    private int hpShown = -1, maxShown = -1;
    private GUIStyle nameStyle, hpStyle;

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (shown != null && !IsLive(shown))
        {
            shown = null;   // switched off (pooled, scene change)
            hideAt = -1f;
        }

        // A dead boss keeps its emptied bar up for a moment; a boss that gives up just fades.
        if (shown != null && !shown.IsAlive && hideAt < 0f)
            hideAt = Time.unscaledTime + lingerSeconds;
        bool lingering = hideAt > 0f && Time.unscaledTime < hideAt;
        if (shown != null && !shown.IsEngaged && !lingering)
        {
            shown = null;
            hideAt = -1f;
        }

        // Nothing shown: take the first boss that is fighting.
        if (shown == null)
        {
            IBossRoster bosses = BattleContext.Bosses;
            for (int i = 0; i < bosses.Count; i++)
            {
                if (!bosses[i].IsEngaged) continue;
                Show(bosses[i]);
                break;
            }
        }

        float target = shown != null ? 1f : 0f;
        alpha = Mathf.MoveTowards(alpha, target, dt / Mathf.Max(0.01f, fadeSeconds));
        if (shown == null) return;

        float max = Mathf.Max(1f, shown.MaxHealth);
        float now = Mathf.Clamp01(shown.Health / max);
        if (now < fill) trailHoldUntil = Time.unscaledTime + trailDelay;   // just hit: the trail waits
        fill = now;
        if (trail < fill) trail = fill;
        else if (Time.unscaledTime >= trailHoldUntil) trail = Mathf.MoveTowards(trail, fill, trailSpeed * dt);

        int hp = Mathf.CeilToInt(Mathf.Max(0f, shown.Health));
        int maxHp = Mathf.RoundToInt(max);
        if (hp != hpShown || maxHp != maxShown)
        {
            hpShown = hp;
            maxShown = maxHp;
            hpText = $"{hp:N0} / {maxHp:N0}";   // built only when it changes, not every frame
        }
    }

    private void Show(IBossHealth boss)
    {
        shown = boss;
        shownName = string.IsNullOrEmpty(boss.BossName) ? "BOSS" : boss.BossName.ToUpperInvariant();
        fill = trail = Mathf.Clamp01(boss.Health / Mathf.Max(1f, boss.MaxHealth));
        hpShown = maxShown = -1;
        hideAt = -1f;
    }

    // A destroyed boss compares equal to null only through UnityEngine.Object.
    private static bool IsLive(IBossHealth boss) =>
        boss is Behaviour b ? b != null && b.isActiveAndEnabled : boss != null;

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || alpha <= 0f || shownName == null) return;
        if (nameStyle == null)
        {
            nameStyle = PirateGUI.Label(font, TextAnchor.MiddleLeft, FontStyle.Bold, PirateGUI.Gold);
            hpStyle = PirateGUI.Label(font, TextAnchor.MiddleRight, FontStyle.Bold, PirateGUI.Parchment);
        }

        float s = PirateGUI.Scale;
        float w = Mathf.Min(width * s, Screen.width - 32f * s), h = 74f * s;
        Rect box = new Rect((Screen.width - w) * 0.5f, Screen.height - h - bottomMargin * s, w, h);

        nameStyle.fontSize = Mathf.RoundToInt(20f * s);
        hpStyle.fontSize = Mathf.RoundToInt(15f * s);

        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        PirateGUI.HealthPanel(box, s, 16f * s, shownName, hpText, fill, trail, fillColor, trailColor, nameStyle, hpStyle);
        GUI.color = old;
    }
}
