using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace VoiceIndicators;

[HarmonyPatch(typeof(VoiceSpeakerPanel))]
internal static class VoiceSpeakerPanelPatches
{
    private static readonly AccessTools.FieldRef<VoiceSpeakerPanel, RectTransform> sSpeakerRowRef =
        AccessTools.FieldRefAccess<VoiceSpeakerPanel, RectTransform>("speakerRow");

    private static readonly AccessTools.FieldRef<VoiceSpeakerPanel, Image> sMeterFillRef =
        AccessTools.FieldRefAccess<VoiceSpeakerPanel, Image>("meterFill");

    [HarmonyPostfix]
    [HarmonyPatch("Initialize")]
    private static void InitializePostfix(VoiceSpeakerPanel __instance)
    {
        RemoteSpeakerList list = RemoteSpeakerList.GetOrCreate(__instance);
        list?.PrepareTemplate(sSpeakerRowRef(__instance), sMeterFillRef(__instance));
    }

    [HarmonyPostfix]
    [HarmonyPatch("OnUpdate")]
    private static void OnUpdatePostfix(VoiceSpeakerPanel __instance)
    {
        RemoteSpeakerList list = RemoteSpeakerList.GetOrCreate(__instance);
        list?.Refresh(sSpeakerRowRef(__instance), sMeterFillRef(__instance));
    }

    [HarmonyPostfix]
    [HarmonyPatch("OnDisable")]
    private static void OnDisablePostfix(VoiceSpeakerPanel __instance)
    {
        RemoteSpeakerList list = __instance != null ? __instance.GetComponent<RemoteSpeakerList>() : null;
        list?.HideAll(clearAssignments: true);
    }
}
