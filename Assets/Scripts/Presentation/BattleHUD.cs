using Ahoy.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ahoy.Presentation
{
    // W5.6 battle progress bar and counters. Reads only IBattleProgress through BattleContext and
    // listens to BattleEvents.BattleEnded: island reclaimed, portals sealed, village integrity, KO
    // count, battle time, the crowds on the field, the meter of the location Zahim is at (GDD HUD). The list of
    // every location lives on the minimap, not here (W8.4). Text is refreshed a few times a second with SetText, which does not allocate.
    public sealed class BattleHUD : MonoBehaviour
    {
        [SerializeField] float refreshSeconds = 0.25f;

        [Header("Island")]
        [Tooltip("Fill whose anchorMax.x is the share of the island won back.")]
        [SerializeField] RectTransform progressFill;
        [SerializeField] TMP_Text progressLabel;
        [SerializeField] TMP_Text portalsLabel;

        [Header("Village")]
        [SerializeField] RectTransform villageFill;
        [SerializeField] Image villageFillImage;
        [SerializeField] TMP_Text villageLabel;
        [SerializeField] Color villageLowColor = new Color(0.85f, 0.2f, 0.15f);
        [SerializeField] Color villageHighColor = new Color(0.3f, 0.8f, 0.3f);

        [Header("Counters")]
        [SerializeField] TMP_Text koLabel;
        [SerializeField] TMP_Text timeLabel;
        [Tooltip("Real crowds fighting at the battle fronts right now.")]
        [SerializeField] TMP_Text fieldLabel;

        [Header("Where Zahim is")]
        [SerializeField] GameObject herePanel;
        [SerializeField] TMP_Text hereName;
        [SerializeField] RectTransform hereFill;
        [SerializeField] TMP_Text hereStatus;

        [Header("End of battle")]
        [SerializeField] GameObject endBanner;
        [SerializeField] TMP_Text endLabel;
        [Tooltip("Show this banner when the battle ends. Off: GameOverScreen shows the victory and village-fallen screens instead.")]
        [SerializeField] bool showEndBanner;

        float nextRefreshAt;

        void OnEnable() => BattleEvents.BattleEnded += OnBattleEnded;
        void OnDisable() => BattleEvents.BattleEnded -= OnBattleEnded;

        void Start()
        {
            if (endBanner != null) endBanner.SetActive(false);
            Refresh();
        }

        void Update()
        {
            if (Time.unscaledTime < nextRefreshAt) return;
            nextRefreshAt = Time.unscaledTime + refreshSeconds;
            Refresh();
        }

        void Refresh()
        {
            IBattleProgress battle = BattleContext.Progress;

            SetFill(progressFill, battle.Progress01);
            progressLabel.SetText("ISLAND RECLAIMED  {0:0}/{1:0}", (float)battle.HeldCount, Mathf.Max(0, battle.LocationCount - 1));
            portalsLabel.SetText("Portals sealed {0:0}/{1:0}", (float)battle.SealedCount, (float)battle.PortalCount);

            float integrity = battle.VillageIntegrity01;
            SetFill(villageFill, integrity);
            if (villageFillImage != null) villageFillImage.color = Color.Lerp(villageLowColor, villageHighColor, integrity);
            villageLabel.SetText("VILLAGE  {0:0}%", integrity * 100f);

            koLabel.SetText("KO  {0:0}", (float)battle.KoCount);
            int seconds = Mathf.FloorToInt(battle.BattleSeconds);
            timeLabel.SetText("Morale {2:0}%   {0:00}:{1:00}", (float)(seconds / 60), (float)(seconds % 60), battle.Morale01 * 100f);
            if (fieldLabel != null)
                fieldLabel.SetText("Allies {0:0}  vs  Monsters {1:0}", (float)battle.FieldAllies, (float)battle.FieldMonsters);

            RefreshHere(battle);
        }

        void RefreshHere(IBattleProgress battle)
        {
            bool here = battle.TryGetLocation(battle.SeenLocationId, out BattleLocationStatus status);
            if (herePanel != null) herePanel.SetActive(here);
            if (!here) return;

            hereName.text = status.Name;   // a cached string from the location, not a new one
            SetFill(hereFill, status.Meter01);
            if (status.Holder == Faction.Village) hereStatus.SetText("Held by the village");
            else if (status.Locked) hereStatus.SetText("Seal more portals to open the breach");
            else if (status.IsPortal) hereStatus.SetText("Portal meter {0:0}%", status.Meter01 * 100f);
            else hereStatus.SetText("Cleared {0:0}%", status.Meter01 * 100f);
        }

        void OnBattleEnded(bool won)
        {
            if (!showEndBanner || endBanner == null) return;
            endBanner.SetActive(true);
            endLabel.SetText(won ? "VICTORY" : "THE VILLAGE HAS FALLEN");
        }

        static void SetFill(RectTransform fill, float value)
        {
            if (fill == null) return;
            Vector2 max = fill.anchorMax;
            max.x = Mathf.Clamp01(value);
            fill.anchorMax = max;
        }
    }
}
