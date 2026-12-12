using Ahoy.Core;
using Ahoy.Presentation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Ahoy.Tools
{
    // Builds the R3 game-over screen. Run Tools > Ahoy > Set Up Game Over with the level scene open,
    // then save the scene. Safe to run again: it only adds what is missing and never overwrites edits.
    //   1. Assets/Prefabs/UI/GameOverScreen.prefab: an overlay canvas with a full-screen dark layer and
    //      a centred menu (title, statistics, score, Main Menu button), wired to GameOverScreen and
    //      Data/Balance/BalanceConfig.asset, which holds the points and timings.
    //   2. An instance of that prefab in the active scene, and an EventSystem if the scene has none.
    static class GameOverSetup
    {
        const string PrefabPath = "Assets/Prefabs/UI/GameOverScreen.prefab";
        const string BalancePath = "Assets/Data/Balance/BalanceConfig.asset";

        static readonly Color CardColor = new Color(0.03f, 0.025f, 0.02f, 0.92f);
        static readonly Color TitleColor = new Color(0.9f, 0.15f, 0.12f);
        static readonly Color StatsColor = new Color(0.95f, 0.92f, 0.85f);
        static readonly Color ScoreColor = new Color(1f, 0.82f, 0.4f);
        static readonly Color ButtonColor = new Color(0.55f, 0.1f, 0.08f);
        static readonly Color ButtonHoverColor = new Color(0.78f, 0.18f, 0.14f);
        static readonly Color ButtonPressedColor = new Color(0.42f, 0.07f, 0.05f);

        [MenuItem("Tools/Ahoy/Set Up Game Over")]
        static void Setup()
        {
            GameObject prefab = LoadOrCreatePrefab();
            if (prefab == null) return;

            var scene = EditorSceneManager.GetActiveScene();
            GameOverScreen existing = Object.FindAnyObjectByType<GameOverScreen>(FindObjectsInactive.Include);
            bool placed = existing == null;
            GameObject instance = placed ? (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene) : existing.gameObject;
            if (placed) Undo.RegisterCreatedObjectUndo(instance, "Set Up Game Over");
            bool addedEventSystem = EnsureEventSystem();

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = instance;
            Debug.Log($"Game over screen {(placed ? "added to" : "already in")} {scene.name}" +
                      $"{(addedEventSystem ? "; EventSystem added" : "")}. Save the scene to keep it. " +
                      $"Points and timings are in {BalancePath} under \"Game over\".");
        }

        static GameObject LoadOrCreatePrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab != null) return prefab;

            var balance = AssetDatabase.LoadAssetAtPath<BalanceConfig>(BalancePath);
            if (balance == null)
            {
                Debug.LogError($"No BalanceConfig at {BalancePath}; the game-over screen reads its points and timings from it.");
                return null;
            }

            GameObject root = BuildScreen(balance);
            prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject BuildScreen(BalanceConfig balance)
        {
            var root = new GameObject("GameOverScreen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;   // above the HUD and the tutorial
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var darken = new GameObject("Darken", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            darken.transform.SetParent(root.transform, false);
            Stretch((RectTransform)darken.transform);
            darken.GetComponent<Image>().color = Color.black;
            var darkenGroup = darken.GetComponent<CanvasGroup>();
            darkenGroup.alpha = 0f;
            darkenGroup.blocksRaycasts = false;

            var menu = new GameObject("Menu", typeof(RectTransform), typeof(CanvasGroup), typeof(Image),
                typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            menu.transform.SetParent(root.transform, false);
            var menuRect = (RectTransform)menu.transform;
            menuRect.anchorMin = menuRect.anchorMax = menuRect.pivot = new Vector2(0.5f, 0.5f);
            menuRect.sizeDelta = new Vector2(640f, 0f);
            menu.GetComponent<Image>().color = CardColor;
            var layout = menu.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(56, 56, 44, 44);
            layout.spacing = 28f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            menu.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var menuGroup = menu.GetComponent<CanvasGroup>();
            menuGroup.alpha = 0f;   // hidden, but active so its layout is sized when it fades in
            menuGroup.interactable = false;
            menuGroup.blocksRaycasts = false;

            TMP_Text title = MakeText(menu.transform, "Title", 72f, TitleColor, FontStyles.Bold | FontStyles.SmallCaps);
            title.text = "Game Over";   // GameOverScreen rewrites it for each ending
            TMP_Text stats = MakeText(menu.transform, "Stats", 32f, StatsColor, FontStyles.Normal);
            stats.lineSpacing = 12f;
            stats.text = "Monsters Defeated   0\nBosses Defeated   0\nBases Claimed   0\nQuests Completed   0\nTime   00:00";
            TMP_Text score = MakeText(menu.transform, "Score", 60f, ScoreColor, FontStyles.Bold);
            score.text = "Score   0\n<size=45%>High Score   0</size>";
            Button button = MakeButton(menu.transform, "Main Menu");

            var screen = root.AddComponent<GameOverScreen>();
            var so = new SerializedObject(screen);
            so.FindProperty("balance").objectReferenceValue = balance;
            so.FindProperty("darken").objectReferenceValue = darkenGroup;
            so.FindProperty("menu").objectReferenceValue = menuGroup;
            so.FindProperty("title").objectReferenceValue = title;
            so.FindProperty("stats").objectReferenceValue = stats;
            so.FindProperty("score").objectReferenceValue = score;
            so.FindProperty("mainMenuButton").objectReferenceValue = button;
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        static Button MakeButton(Transform parent, string label)
        {
            var go = new GameObject("MainMenuButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = Color.white;   // tinted by the colour states below
            go.GetComponent<LayoutElement>().preferredHeight = 72f;
            var button = go.GetComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = ButtonColor;
            colors.highlightedColor = colors.selectedColor = ButtonHoverColor;
            colors.pressedColor = ButtonPressedColor;
            button.colors = colors;

            TMP_Text text = MakeText(go.transform, "Label", 34f, Color.white, FontStyles.Bold);
            text.text = label;
            Stretch((RectTransform)text.transform);
            return button;
        }

        static TMP_Text MakeText(Transform parent, string name, float size, Color color, FontStyles style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.color = color;
            text.fontStyle = style;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
            return text;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static bool EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) != null) return false;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Undo.RegisterCreatedObjectUndo(go, "Set Up Game Over");
            return true;
        }
    }
}
