using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ahoy.Presentation
{
    // W8.4: gives the uGUI battle HUD the same pirate look as QuestHUD and PortPromptHUD: dark wood
    // panels, gold trim, a gold-edged bar track and parchment lettering in the project font.
    // It only swaps sprites, colours and the font once in Awake. It never moves or resizes anything,
    // so BattleHUD keeps full control of the fills. Sprites are drawn from code, so no art is needed.
    public sealed class PirateSkin : MonoBehaviour
    {
        [Tooltip("TextMeshPro font asset made from the project font (Window > TextMeshPro > Font Asset Creator).")]
        [SerializeField] private TMP_FontAsset font;
        [Tooltip("Every TMP text under this object gets the font and the parchment colour.")]
        [SerializeField] private Transform textRoot;
        [SerializeField] private bool recolorText = true;

        [Header("Parts to restyle")]
        [Tooltip("Backgrounds that become wood panels with gold trim (top bar, location panel, KO box).")]
        [SerializeField] private Image[] panels;
        [Tooltip("Bar backgrounds that become a dark track with a thin gold edge.")]
        [SerializeField] private Image[] bars;
        [Tooltip("The coloured fill inside a bar. Only its shape changes, so its colour stays as BattleHUD sets it.")]
        [SerializeField] private Image[] fills;

        [Header("Palette")]
        [SerializeField] private Color wood = new Color(0.17f, 0.10f, 0.06f, 0.94f);
        [SerializeField] private Color gold = new Color(0.93f, 0.74f, 0.29f, 1f);
        [SerializeField] private Color goldDark = new Color(0.55f, 0.38f, 0.12f, 1f);
        [SerializeField] private Color track = new Color(0.05f, 0.03f, 0.02f, 0.75f);
        [SerializeField] private Color parchment = new Color(0.96f, 0.91f, 0.78f, 1f);

        private const int TextureSize = 32;
        private Sprite panelSprite, barSprite, fillSprite;

        private void Awake()
        {
            panelSprite = MakeSprite(10, 2f, wood, gold);
            barSprite = MakeSprite(5, 1f, track, goldDark);
            fillSprite = MakeSprite(5, 0f, Color.white, Color.white);

            Apply(panels, panelSprite, true);
            Apply(bars, barSprite, true);
            Apply(fills, fillSprite, false);

            if (textRoot == null) return;
            TMP_Text[] texts = textRoot.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (font != null) texts[i].font = font;
                if (recolorText) texts[i].color = parchment;
            }
        }

        private void OnDestroy()
        {
            Release(panelSprite);
            Release(barSprite);
            Release(fillSprite);
        }

        private static void Apply(Image[] images, Sprite sprite, bool resetColor)
        {
            if (images == null) return;
            for (int i = 0; i < images.Length; i++)
            {
                Image image = images[i];
                if (image == null) continue;
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 1f;
                if (resetColor) image.color = Color.white;   // the sprite already carries its colours
            }
        }

        private static void Release(Sprite sprite)
        {
            if (sprite == null) return;
            Destroy(sprite.texture);
            Destroy(sprite);
        }

        // A rounded square with an edge line, cut into nine slices so it stretches to any size.
        private static Sprite MakeSprite(int radius, float border, Color fill, Color edge)
        {
            var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[TextureSize * TextureSize];
            float half = TextureSize * 0.5f;
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    // Signed distance to a rounded square: negative inside, zero on the edge.
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                    float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
                    float d = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;

                    Color c = Color.Lerp(fill, edge, Mathf.Clamp01(d + border + 0.5f));
                    c.a *= Mathf.Clamp01(0.5f - d);
                    pixels[y * TextureSize + x] = c;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();

            float slice = radius + Mathf.CeilToInt(border);
            return Sprite.Create(tex, new Rect(0f, 0f, TextureSize, TextureSize), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, new Vector4(slice, slice, slice, slice));
        }
    }
}
