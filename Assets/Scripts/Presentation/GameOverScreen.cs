using Ahoy.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ahoy.Presentation
{
    // The end of a run, whichever way it ends: the screen dims and after a short beat a menu shows
    // the title, this run's statistics and score, and a button back to the main menu.
    //   R3 game over: Zahim's HP hits 0 (PlayerCamera circles his body)  -> "Game Over / You have fallen"
    //   The village falls (BattleEnded false)                            -> "Game Over / The village has fallen"
    //   The great breach is sealed (BattleEnded true, GDD Victory)       -> "Victory / The island is reclaimed"
    // The first ending wins; later news is ignored. Listens to Core news only (Code Patterns 2.5):
    // BattleEvents.PlayerDied, BattleEnded, QuestCompleted, UnitKilled and PortalPhaseChanged.
    // Points and timings come from BalanceConfig; the best score is kept in PlayerPrefs.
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
        [Tooltip("The heading. Its text and colour are set by how the run ended.")]
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text stats;
        [SerializeField] TMP_Text score;
        [SerializeField] Button mainMenuButton;

        [Header("Endings")]
        [SerializeField] string gameOverTitle = "Game Over";
        [Tooltip("Under the title when Zahim's HP ran out.")]
        [SerializeField] string playerFellLine = "You have fallen";
        [Tooltip("Under the title when the monsters overran the village.")]
        [SerializeField] string villageFellLine = "The village has fallen";
        [SerializeField] Color defeatColor = new Color(0.9f, 0.15f, 0.12f, 1f);
        [SerializeField] string victoryTitle = "Victory";
        [Tooltip("Under the title when the great breach is sealed.")]
        [SerializeField] string victoryLine = "The island is reclaimed";
        [SerializeField] Color victoryColor = new Color(0.93f, 0.74f, 0.29f, 1f);

        // State (Code Patterns 2.2): None while playing; any other value is how the run ended.
        enum Ending { None, PlayerFell, VillageFell, Victory }

        int bossesDefeated;
        int questsCompleted;
        Ending ending;
        bool menuShown;
        float endedAt;

        bool Ended => ending != Ending.None;

        void Awake()
        {
            Debug.Assert(balance != null && darken != null && menu != null && title != null && stats != null && score != null && mainMenuButton != null,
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
            BattleEvents.BattleEnded += OnBattleEnded;
            BattleEvents.QuestCompleted += OnQuestCompleted;
            BattleEvents.UnitKilled += OnUnitKilled;
            BattleEvents.PortalPhaseChanged += OnPortalPhaseChanged;
        }

        void OnDisable()
        {
            BattleEvents.PlayerDied -= OnPlayerDied;
            BattleEvents.BattleEnded -= OnBattleEnded;
            BattleEvents.QuestCompleted -= OnQuestCompleted;
            BattleEvents.UnitKilled -= OnUnitKilled;
            BattleEvents.PortalPhaseChanged -= OnPortalPhaseChanged;
        }

        // ── Statistics ───────────────────────────────────────────────────────────────────
        // Land bosses report their own death; a sea guardian is a ship, so its sea portal sealing is the kill.
        void OnUnitKilled(IUnit unit, IUnit killer)
        {
            if (Ended || unit == null || unit.Faction != Faction.Monsters) return;
            if (unit.Tier >= Tier.Guardian) bossesDefeated++;
        }

        void OnPortalPhaseChanged(int locationId, PortalPhase phase)
        {
            if (Ended || phase != PortalPhase.Sealed) return;
            if (BattleContext.Progress.TryGetLocation(locationId, out BattleLocationStatus status) && status.Kind == LocationKind.SeaPortal)
                bossesDefeated++;
        }

        void OnQuestCompleted(string questId)
        {
            if (!Ended) questsCompleted++;
        }

        // ── Flow ─────────────────────────────────────────────────────────────────────────
        void OnPlayerDied() => End(Ending.PlayerFell);

        void OnBattleEnded(bool won) => End(won ? Ending.Victory : Ending.VillageFell);

        // The one place the run ends; the first ending sticks (a death behind the victory screen
        // changes nothing).
        void End(Ending how)
        {
            if (Ended) return;
            ending = how;
            endedAt = Time.unscaledTime;
            WriteTitle();
            WriteStats();   // frozen at the moment the run ended
        }

        void Update()
        {
            if (!Ended) return;
            float t = Time.unscaledTime - endedAt;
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

        void WriteTitle()
        {
            if (title == null) return;
            bool won = ending == Ending.Victory;
            string line = ending switch
            {
                Ending.Victory => victoryLine,
                Ending.VillageFell => villageFellLine,
                _ => playerFellLine,
            };
            // One text, the line smaller under the heading, like the score's high-score line.
            title.text = $"{(won ? victoryTitle : gameOverTitle)}\n<size=45%>{line}</size>";
            title.color = won ? victoryColor : defeatColor;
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
