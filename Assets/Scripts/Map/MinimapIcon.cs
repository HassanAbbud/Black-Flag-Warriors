using UnityEngine;
using UnityEngine.UI;

public class MinimapIcon : MonoBehaviour
{
    public Image body;
    public Image battleSwords;

    [Header("Battle Flash")]
    public float flashSpeed = 3f;
    public Color flashColor = Color.white;

    [Header("Guide Blink")]
    public float guideBlinkSpeed = 3f;
    [Range(0f, 1f)] public float guideMinAlpha = 0.15f;
    public float guideScalePulse = 0.25f;

    // Set by MinimapController every frame
    bool isGuide;
    public void SetGuide(bool value) => isGuide = value;

    public void Bind(MinimapMarker m, Sprite sprite)
    {
        body.sprite = sprite;
        body.color = m.color;
        body.rectTransform.localScale = Vector3.one;
        battleSwords.gameObject.SetActive(false);
        isGuide = false;   // reset on pool reuse
    }

    public void Tick(MinimapMarker m)
    {
        Color baseColor = m.color;
        float baseScale = 1f;

        // Guide pulse (computed once, used for alpha + scale)
        float g = isGuide
            ? Mathf.PingPong(Time.unscaledTime * guideBlinkSpeed, 1f)
            : 1f;

        if (isGuide)
            baseScale *= 1f + guideScalePulse * g;

        // Battle flash: changes RGB and adds scale pulse, shows swords
        if (m.InBattle)
        {
            float t = Mathf.PingPong(Time.unscaledTime * flashSpeed, 1f);
            baseColor = Color.Lerp(m.color, flashColor, t);
            baseScale *= 1f + 0.15f * t;

            if (!battleSwords.gameObject.activeSelf)
                battleSwords.gameObject.SetActive(true);
            battleSwords.rectTransform.localScale = Vector3.one * (1f + 0.25f * t);
        }
        else
        {
            if (battleSwords.gameObject.activeSelf)
                battleSwords.gameObject.SetActive(false);
        }

        // Alpha is controlled by guide only (so battle RGB flash doesn't fight guide alpha)
        baseColor.a = isGuide
            ? Mathf.Lerp(guideMinAlpha, m.color.a, g)
            : m.color.a;

        body.color = baseColor;
        body.rectTransform.localScale = Vector3.one * baseScale;
    }
}