using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace VoiceIndicators;

[HarmonyPatch(typeof(Unit))]
internal static class UnitLifecyclePatches
{
    [HarmonyPostfix]
    [HarmonyPatch(nameof(Unit.BindObject))]
    private static void BindObjectPostfix(Unit __instance, ObjectModel obj)
    {
        TeacherVoiceIconManager.OnUnitBindObject(__instance, obj);
    }

    [HarmonyPrefix]
    [HarmonyPatch(nameof(Unit.DisBindObject))]
    private static void DisBindObjectPrefix(Unit __instance, ObjectModel obj)
    {
        TeacherVoiceIconManager.OnUnitDisBindObject(__instance, obj);
    }

    [HarmonyPostfix]
    [HarmonyPatch("OnPassive")]
    private static void OnPassivePostfix(Unit __instance)
    {
        TeacherVoiceIconManager.OnUnitInactiveOrRecycled(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch("OnRecycle")]
    private static void OnRecyclePostfix(Unit __instance)
    {
        TeacherVoiceIconManager.OnUnitInactiveOrRecycled(__instance);
    }
}

[HarmonyPatch(typeof(ObjectModel), nameof(ObjectModel.OnDisBind))]
internal static class ObjectModelDisBindPatch
{
    [HarmonyPrefix]
    private static void Prefix(ObjectModel __instance)
    {
        TeacherVoiceIconManager.OnModelDisBind(__instance);
    }
}

[HarmonyPatch(typeof(NameLabelComponent), nameof(NameLabelComponent.OnBindObj))]
internal static class NameLabelAssetCapturePatch
{
    private static readonly AccessTools.FieldRef<NameLabelComponent, RectTransform> sVoiceMeterRef =
        AccessTools.FieldRefAccess<NameLabelComponent, RectTransform>("mVoiceMeter");

    private static readonly AccessTools.FieldRef<NameLabelComponent, Image> sVoiceFillRef =
        AccessTools.FieldRefAccess<NameLabelComponent, Image>("mVoiceFill");

    [HarmonyPostfix]
    private static void Postfix(NameLabelComponent __instance)
    {
        if (__instance == null)
        {
            return;
        }
        VoiceIconAssets.CaptureFromNameLabel(sVoiceMeterRef(__instance), sVoiceFillRef(__instance));
    }
}

[HarmonyPatch(typeof(VoiceManager), nameof(VoiceManager.LeaveRoom))]
internal static class VoiceManagerLeaveRoomPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        RemoteVoiceTracker.Clear();
        RemoteSpeakerList.HideAllInstances();
        TeacherVoiceIconManager.ClearAll();
    }
}

[HarmonyPatch(typeof(RoomManager), "ResetRoomSettings")]
internal static class RoomManagerResetPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        RemoteVoiceTracker.Clear();
        RemoteSpeakerList.HideAllInstances();
        TeacherVoiceIconManager.ClearAll();
    }
}
