using UnityEngine;

namespace VoiceIndicators;

[DefaultExecutionOrder(1000)]
internal sealed class VoiceIndicatorsDriver : MonoBehaviour
{
    private void LateUpdate()
    {
        TeacherVoiceIconManager.LateUpdateAll();
    }

    private void OnDestroy()
    {
        TeacherVoiceIconManager.ClearAll();
        RemoteVoiceTracker.Clear();
    }
}
