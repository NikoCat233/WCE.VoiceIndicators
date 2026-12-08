using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace VoiceIndicators;

/// <summary>
/// Caches the game's built-in microphone sprite and vanilla overhead meter styling
/// so the standalone teacher icon reuses native art assets without shipping custom textures.
/// </summary>
internal static class VoiceIconAssets
{
    private static readonly AccessTools.FieldRef<VoiceSpeakerPanel, Image> sSpeakerPanelMeterFillRef =
        AccessTools.FieldRefAccess<VoiceSpeakerPanel, Image>("meterFill");

    // Defaults verified from Model_Student.prefab (NameLable/VoiceMeter and NameLable/VoiceMeter/Fill).
    private static Sprite sMicSprite;
    private static Color sOverheadBgColor = new Color(0f, 0f, 0f, 0.9137255f);
    private static Color sOverheadFillColor = new Color(0.18431373f, 0.83137256f, 0.3764706f, 1f);
    private static Vector2 sOverheadSize = new Vector2(0.11f, 0.22f);
    private static Vector3 sOverheadFillScale = new Vector3(0.9125f, 0.95f, 1f);

    public static Color OverheadBgColor => sOverheadBgColor;
    public static Color OverheadFillColor => sOverheadFillColor;
    public static Vector2 OverheadSize => sOverheadSize;
    public static Vector3 OverheadFillScale => sOverheadFillScale;

    public static void CaptureFromSpeakerPanel(Image meterFill)
    {
        if (meterFill == null)
        {
            return;
        }

        if (sMicSprite == null && meterFill.sprite != null)
        {
            sMicSprite = meterFill.sprite;
        }

        if (sMicSprite == null && meterFill.transform.parent != null)
        {
            Image parentImage = meterFill.transform.parent.GetComponent<Image>();
            if (parentImage != null && parentImage.sprite != null)
            {
                sMicSprite = parentImage.sprite;
            }
        }
    }

    public static void CaptureFromNameLabel(RectTransform voiceMeter, Image voiceFill)
    {
        if (voiceFill != null)
        {
            if (voiceFill.sprite != null)
            {
                sMicSprite = voiceFill.sprite;
            }
            sOverheadFillColor = voiceFill.color;
            Vector3 fillScale = voiceFill.transform.localScale;
            if (fillScale.x > 0.01f && fillScale.y > 0.01f)
            {
                sOverheadFillScale = fillScale;
            }
        }

        if (voiceMeter != null)
        {
            Image bg = voiceMeter.GetComponent<Image>();
            if (bg != null)
            {
                if (sMicSprite == null && bg.sprite != null)
                {
                    sMicSprite = bg.sprite;
                }
                sOverheadBgColor = bg.color;
            }

            Vector2 size = voiceMeter.sizeDelta;
            if (size.x > 0.01f && size.y > 0.01f)
            {
                sOverheadSize = size;
            }
        }
    }

    public static Sprite TryGetMicSprite()
    {
        if (sMicSprite != null)
        {
            return sMicSprite;
        }

        VoiceSpeakerPanel panel = Object.FindObjectOfType<VoiceSpeakerPanel>(includeInactive: true);
        if (panel != null)
        {
            CaptureFromSpeakerPanel(sSpeakerPanelMeterFillRef(panel));
        }

        return sMicSprite;
    }
}
