using System.Collections.Generic;
using UnityEngine;

namespace VoiceIndicators;

internal readonly struct RemoteVoiceEntry
{
    public readonly ulong Uid;
    public readonly Unit Unit;
    public readonly float Level;

    public RemoteVoiceEntry(ulong uid, Unit unit, float level)
    {
        Uid = uid;
        Unit = unit;
        Level = level;
    }
}

/// <summary>
/// Per-frame shared remote voice activity snapshot consumed by both the HUD speaker list
/// and the standalone teacher overhead voice indicator.
/// Calls <see cref="VoiceManager.CollectVoiceActivity"/> at most once per Unity frame.
/// </summary>
internal static class RemoteVoiceTracker
{
    private static readonly List<VoiceActivity> sRawActivities = new List<VoiceActivity>(16);
    private static readonly Dictionary<ulong, RemoteVoiceEntry> sActiveByUid = new Dictionary<ulong, RemoteVoiceEntry>(16);
    private static int sSampledFrame = -1;

    public static IReadOnlyDictionary<ulong, RemoteVoiceEntry> ActiveByUid => sActiveByUid;

    public static void EnsureSampled()
    {
        int frame = Time.frameCount;
        if (sSampledFrame == frame)
        {
            return;
        }
        sSampledFrame = frame;
        sActiveByUid.Clear();

        if (!MonoSingletonT<VoiceManager>.IsSingletonActive() ||
            !MonoSingletonT<RoomManager>.IsSingletonActive() ||
            !MonoSingletonT<UnitManager>.IsSingletonActive())
        {
            return;
        }

        VoiceManager voiceManager = MonoSingletonT<VoiceManager>.Instance;
        RoomManager roomManager = MonoSingletonT<RoomManager>.Instance;
        if (voiceManager == null || roomManager == null)
        {
            return;
        }

        sRawActivities.Clear();
        voiceManager.CollectVoiceActivity(sRawActivities);

        for (int i = 0; i < sRawActivities.Count; i++)
        {
            VoiceActivity activity = sRawActivities[i];
            if (activity.IsLocal || string.IsNullOrEmpty(activity.VoiceId) || !(activity.Level > 0f))
            {
                continue;
            }

            Unit unit = roomManager.FindVoicePlayer(activity.VoiceId);
            if (!IsEligibleRemotePlayer(unit, roomManager))
            {
                continue;
            }

            float level = Mathf.Clamp01(activity.Level);
            if (!(level > 0f))
            {
                continue;
            }

            if (sActiveByUid.TryGetValue(unit.UID, out RemoteVoiceEntry existing))
            {
                if (level > existing.Level)
                {
                    sActiveByUid[unit.UID] = new RemoteVoiceEntry(unit.UID, unit, level);
                }
            }
            else
            {
                sActiveByUid[unit.UID] = new RemoteVoiceEntry(unit.UID, unit, level);
            }
        }
    }

    public static bool TryGetRemoteLevel(ulong uid, out float level)
    {
        EnsureSampled();
        if (sActiveByUid.TryGetValue(uid, out RemoteVoiceEntry entry))
        {
            level = entry.Level;
            return true;
        }

        level = 0f;
        return false;
    }

    public static void Clear()
    {
        sSampledFrame = -1;
        sRawActivities.Clear();
        sActiveByUid.Clear();
    }

    private static bool IsEligibleRemotePlayer(Unit unit, RoomManager roomManager)
    {
        if (unit == null || !unit.isActived || unit.IsDead)
        {
            return false;
        }
        if (!unit.isPlayer || unit.isLocal || unit.isLocalPlayer)
        {
            return false;
        }
        if (roomManager.IsPlayerVoiceMuted(unit.UID))
        {
            return false;
        }
        return true;
    }
}
