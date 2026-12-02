using Ahoy.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ahoy.Presentation
{
    // R3 game over: when Zahim's HP hits 0 the screen dims, PlayerCamera circles his body, and after
    // a short beat a menu shows "Game Over", this run's statistics and score, and a button back to
    // the main menu. Listens to Core news only (Code Patterns 2.5): BattleEvents.PlayerDied,
    // QuestCompleted, UnitKilled and PortalPhaseChanged. Points and timings come from BalanceConfig;
    // the best score is kept in PlayerPrefs.
    //
    // Lives on Prefabs/UI/GameOverScreen.prefab, built by Tools > Ahoy > Set Up Game Over.
    public sealed class GameOverScreen : MonoBehaviour
    {
        const string HighScoreKey = "Ahoy.HighScore";

        [SerializeField] BalanceConfig balance;
        [Tooltip("Scene the button loads. It must be listed in Build Settings.")]
        [SerializeField] string mainMenuScene = "MainMenu";

        [Header("UI")]
        [Tooltip("Full-screen dark layer.")]
        [SerializeField] CanvasGroup darken;
        [Tooltip("The menu card. Kept active and hidden by its alpha, so its layout is sized before it shows.")]
        [SerializeField] CanvasGroup menu;
        [SerializeField] TMP_Text stats;
        [SerializeField] TMP_Text score;
        [SerializeField] Button mainMenuButton;

        int bossesDefeated;
        int questsCompleted;
        bool dead;
        bool menuShown;
        float diedAt;

        void Awake()
        {
            Debug.Assert(balance != null && darken != null && menu != null && stats != null && score != null && mainMenuButton != null,
                         "GameOverScreen is missing a reference; run Tools > Ahoy > Set Up Game Over", this);
            mainMenuButton.onClick.AddListener(ReturnToMainMenu);
            darken.alpha = 0f;
            darken.blocksRaycasts = false;
            menu.alpha = 0f;
            menu.interactable = false;
            menu.blocksRaycasts = false;
        }

        void OnEnable()
        {
            BattleEvents.PlayerDied += OnPlayerDied;
            BattleEvents.QuestCompleted += OnQuestCompleted;
            BattleEvents.UnitKilled += OnUnitKilled;
            BattleEvents.PortalPhaseChanged += OnPortalPhaseChanged;
        }

        void OnDisable()
        {
            BattleEvents.PlayerDied -= OnPlayerDied;
            BattleEvents.QuestCompleted -= OnQuestCompleted;
            BattleEvents.UnitKilled -= OnUnitKilled;
            BattleEvents.PortalPhaseChanged -= OnPortalPhaseChanged;
        }

        // ── Statistics ───────────────────────────────────────────────────────────────────
        // Land bosses report their own death; a sea guardian is a ship, so its sea portal sealing is the kill.
        void OnUnitKilled(IUnit unit, IUnit killer)
        {
            if (dead || unit == null || unit.Faction != Faction.Monsters) return;
            if (unit.Tier >= Tier.Guardian) bossesDefeated++;
        }

        void OnPortalPhaseChanged(int locationId, PortalPhase phase)
        {
            if (dead || phase != PortalPhase.Sealed) return;
            if (BattleContext.Progress.TryGetLocation(locationId, out BattleLocationStatus status) && status.Kind == LocationKind.SeaPortal)
                bossesDefeated++;
        }

        void OnQuestCompleted(string questId)
        {
            if (!dead) questsCompleted++;
        }

        // ── Flow ─────────────────────────────────────────────────────────────────────────
        void OnPlayerDied()
        {
            if (dead) return;
            dead = true;
            diedAt = Time.unscaledTime;
            WriteStats();   // frozen at the moment of death
        }

        void Update()
        {
            if (!dead) return;
            float t = Time.unscaledTime - diedAt;
            darken.alpha = balance.gameOverDarkenAlpha * Mathf.Clamp01(t / balance.gameOverDarkenSeconds);

            if (t < balance.gameOverMenuDelay) return;
            if (!menuShown) ShowMenu();
            menu.alpha = Mathf.Clamp01((t - balance.gameOverMenuDelay) / balance.gameOverMenuFadeSeconds);
        }

        void ShowMenu()
        {
            menuShown = true;
            menu.interactable = true;
            menu.blocksRaycasts = true;
            darken.blocksRaycasts = true;   // nothing behind the menu takes clicks
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(mainMenuButton.gameObject);   // gamepad
        }

        void WriteStats()
        {
            IBattleProgress battle = BattleContext.Progress;
            int monsters = battle.KoCount;
            int bases = battle.HeldCount;
            int seconds = Mathf.FloorToInt(battle.BattleSeconds);
            stats.SetText("Monsters Defeated   {0:0}\nBosses Defeated   {1:0}\nBases Claimed   {2:0}\nQuests Completed   {3:0}\nTime   {4:00}:{5:00}",
                          (float)monsters, (float)bossesDefeated, (float)bases, (float)questsCompleted, (float)(seconds / 60), (float)(seconds % 60));

            int runScore = monsters * balance.scorePerMonster + bossesDefeated * balance.scorePerBoss
                         + bases * balance.scorePerBase + questsCompleted * balance.scorePerQuest;
            int best = PlayerPrefs.GetInt(HighScoreKey, 0);
            if (runScore > best)
            {
                PlayerPrefs.SetInt(HighScoreKey, runScore);
                PlayerPrefs.Save();
                score.SetText("Score   {0:0}\n<size=45%>New High Score!</size>", (float)runScore);
            }
            else score.SetText("Score   {0:0}\n<size=45%>High Score   {1:0}</size>", (float)runScore, (float)best);
        }

        void ReturnToMainMenu()
        {
            Time.timeScale = 1f;   // in case a pause was left on
            SceneManager.LoadScene(mainMenuScene);
        }
    }
}
