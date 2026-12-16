using Ahoy.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ahoy.Presentation
{
    // Shows the chain as it is played: one button chip per press (light cream, strong red), each
    // popping in, and the move's name when it has one ("Combo 4 · Rising Slam"). Fades out once the
    // chain ends. Builds its chips once at load and only toggles and scales them after that.
    public sealed class ComboHUD : MonoBehaviour
    {
        const int MaxChips = 6;   // five lights, or n-1 lights and a strong, plus a smash

        [SerializeField] Vector2 anchor = new Vector2(0.5f, 0.24f);
        [SerializeField] float chipSize = 58f;
        [SerializeField] float chipGap = 14f;
        [SerializeField] Color lightColor = new Color(0.98f, 0.9f, 0.68f);
        [SerializeField] Color strongColor = new Color(0.85f, 0.25f, 0.15f);
        [SerializeField] Color lightText = new Color(0.2f, 0.13f, 0.07f);
        [SerializeField] Color strongText = Color.white;
        [Tooltip("Seconds the finished chain stays up before fading.")]
        [SerializeField] float holdSeconds = 1.1f;
        [SerializeField] float fadeSeconds = 0.35f;
        [SerializeField] float popSeconds = 0.18f;
        [SerializeField] float popScale = 1.7f;

        PlayerAttack attack;
        CanvasGroup group;
        readonly RectTransform[] chips = new RectTransform[MaxChips];
        readonly Image[] chipFills = new Image[MaxChips];
        readonly TMP_Text[] chipLabels = new TMP_Text[MaxChips];
        readonly float[] chipBorn = new float[MaxChips];
        TMP_Text nameLabel;
        float nameBorn = -1f;
        int count;
        float idleSince = -1f;

        void Awake()
        {
            TMP_Text style = GetComponentInParent<Canvas>().GetComponentInChildren<TMP_Text>(true);
            Debug.Assert(style != null, "ComboHUD: needs a TMP label on its canvas to borrow the font", this);

            var root = new GameObject("ComboHUD", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            root.SetParent(transform, false);
            root.anchorMin = root.anchorMax = anchor;
            root.sizeDelta = new Vector2(MaxChips * (chipSize + chipGap), chipSize * 2f);
            group = root.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            for (int i = 0; i < MaxChips; i++)
            {
                var chip = new GameObject("Chip" + i, typeof(RectTransform), typeof(Image), typeof(Outline)).GetComponent<RectTransform>();
                chip.SetParent(root, false);
                chip.sizeDelta = new Vector2(chipSize * 1.25f, chipSize);
                chipFills[i] = chip.GetComponent<Image>();
                chip.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.6f);
                chipLabels[i] = MakeLabel(chip, style, chipSize * 0.42f);
                chips[i] = chip;
                chip.gameObject.SetActive(false);
            }

            nameLabel = MakeLabel(root, style, chipSize * 0.55f);
            nameLabel.rectTransform.anchoredPosition = new Vector2(0f, -chipSize * 1.05f);
            nameLabel.rectTransform.sizeDelta = new Vector2(900f, chipSize);
        }

        static TMP_Text MakeLabel(RectTransform parent, TMP_Text style, float size)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(parent, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.sizeDelta = Vector2.zero;
            label.font = style.font;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        void OnEnable()
        {
            if (attack == null) attack = FindAnyObjectByType<PlayerAttack>();
            if (attack != null) attack.Started += OnStarted;
        }

        void OnDisable()
        {
            if (attack != null) attack.Started -= OnStarted;
        }

        void OnStarted(AttackDef move, bool strong, bool opener)
        {
            if (opener) Clear();
            if (count < MaxChips)
            {
                int i = count++;
                chipFills[i].color = strong ? strongColor : lightColor;
                chipLabels[i].color = strong ? strongText : lightText;
                chipLabels[i].text = ControlGlyphs.Key(strong ? ControlGlyphs.Control.Heavy : ControlGlyphs.Control.Light);
                chipBorn[i] = Time.unscaledTime;
                chips[i].gameObject.SetActive(true);
                Layout();
            }
            if (!string.IsNullOrEmpty(move.comboName))
            {
                nameLabel.text = move.comboName;
                nameLabel.color = strong ? strongColor : lightColor;
                nameBorn = Time.unscaledTime;
            }
            group.alpha = 1f;
            idleSince = -1f;
        }

        void Clear()
        {
            for (int i = 0; i < count; i++) chips[i].gameObject.SetActive(false);
            count = 0;
            nameLabel.text = string.Empty;
            nameBorn = -1f;
        }

        void Layout()
        {
            float step = chipSize * 1.25f + chipGap;
            float left = -(count - 1) * step * 0.5f;
            for (int i = 0; i < count; i++) chips[i].anchoredPosition = new Vector2(left + i * step, chipSize * 0.5f);
        }

        void Update()
        {
            if (group == null || group.alpha <= 0f) return;
            float now = Time.unscaledTime;

            for (int i = 0; i < count; i++) chips[i].localScale = Vector3.one * Pop(now - chipBorn[i]);
            nameLabel.rectTransform.localScale = Vector3.one * (nameBorn < 0f ? 1f : Pop(now - nameBorn));

            // The chain is over once no move plays; hold, then fade, then start fresh next time.
            if (attack != null && attack.Current != null) { idleSince = -1f; group.alpha = 1f; return; }
            if (idleSince < 0f) idleSince = now;
            float faded = (now - idleSince - holdSeconds) / fadeSeconds;
            group.alpha = 1f - Mathf.Clamp01(faded);
            if (group.alpha <= 0f) Clear();
        }

        // Starts big and snaps to size with a small overshoot.
        float Pop(float age)
        {
            float t = Mathf.Clamp01(age / popSeconds);
            float back = 1f + (popScale - 1f) * (1f - t) * (1f - t);
            return back - Mathf.Sin(t * Mathf.PI) * 0.08f;
        }
    }
}
