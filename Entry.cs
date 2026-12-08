using HarmonyLib;
using UnityEngine;
using WorstClassEver.ModAPI;

namespace VoiceIndicators;

public sealed class Entry : IMod
{
    private const string HarmonyId = "niko233.voiceindicators";

    public void OnLoad(ModContext context)
    {
        Harmony harmony = new Harmony(HarmonyId);
        harmony.PatchAll(typeof(Entry).Assembly);

        GameObject driverObj = new GameObject("VoiceIndicatorsDriver");
        Object.DontDestroyOnLoad(driverObj);
        driverObj.AddComponent<VoiceIndicatorsDriver>();

        context?.Log?.Invoke("[VoiceIndicators] Loaded.");
    }
}
