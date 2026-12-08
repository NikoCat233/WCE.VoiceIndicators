using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace VoiceIndicators;

/// <summary>
/// Manages standalone overhead voice icons exclusively for remote teachers whose overhead name is hidden.
/// Students never enter this path.
/// </summary>
internal static class TeacherVoiceIconManager
{
    private const string IconObjectName = "VoiceIndicators_TeacherVoiceIcon";
    private const float HeadEffectVerticalOffset = 0.05f;
    private const float HeadPositionFallbackOffset = 0.65f;
    private const float RootFallbackOffset = 2.15f;
    private const float LevelAttackSpeed = 8f;
    private const float LevelDecaySpeed = 4f;

    private sealed class TeacherIconHandle
    {
        public Unit Unit;
        public ObjectModel Model;
        public Transform AnchorTransform;
        public float VerticalOffset;
        public GameObject Root;
        public RectTransform RootRect;
        public Image BackgroundImage;
        public Image FillImage;
        public float DisplayedLevel;
        public bool IsSpriteBound;

        public bool TryBindSprite()
        {
            if (IsSpriteBound && BackgroundImage != null && BackgroundImage.sprite != null &&
                FillImage != null && FillImage.sprite != null)
            {
                return true;
            }

            Sprite sprite = VoiceIconAssets.TryGetMicSprite();
            if (sprite == null || BackgroundImage == null || FillImage == null)
            {
                return false;
            }

            BackgroundImage.sprite = sprite;
            BackgroundImage.color = VoiceIconAssets.OverheadBgColor;

            FillImage.sprite = sprite;
            FillImage.color = VoiceIconAssets.OverheadFillColor;
            FillImage.transform.localScale = VoiceIconAssets.OverheadFillScale;

            if (RootRect != null)
            {
                RootRect.sizeDelta = VoiceIconAssets.OverheadSize;
            }

            IsSpriteBound = true;
            return true;
        }

        public void HideAndReset()
        {
            DisplayedLevel = 0f;
            if (FillImage != null)
            {
                FillImage.fillAmount = 0f;
            }
            if (Root != null)
            {
                Root.SafeSetActive(false);
            }
        }

        public void DestroyIcon()
        {
            DisplayedLevel = 0f;
            IsSpriteBound = false;
            if (Root != null)
            {
                Root.SetActive(false);
                Root.transform.SetParent(null, worldPositionStays: false);
                Object.Destroy(Root);
            }
            Root = null;
            RootRect = null;
            BackgroundImage = null;
            FillImage = null;
            AnchorTransform = null;
            Model = null;
            Unit = null;
        }
    }

    private static readonly Dictionary<ObjectModel, TeacherIconHandle> sByModel = new Dictionary<ObjectModel, TeacherIconHandle>(4);
    private static readonly List<ObjectModel> sPruneBuffer = new List<ObjectModel>(4);

    public static void OnUnitBindObject(Unit unit, ObjectModel obj)
    {
        if (obj != null)
        {
            RemoveByModel(obj);
            DestroyAnyOrphanIconChildren(obj);
        }

        if (unit != null)
        {
            RemoveByUnit(unit, exceptModel: obj);
        }

        if (obj == null || !IsEligibleRemoteTeacher(unit))
        {
            return;
        }

        EnsureHandle(unit, obj);
    }

    public static void OnUnitDisBindObject(Unit unit, ObjectModel obj)
    {
        if (obj != null)
        {
            RemoveByModel(obj);
            DestroyAnyOrphanIconChildren(obj);
        }

        if (unit != null)
        {
            RemoveByUnit(unit, exceptModel: null);
        }
    }

    public static void OnModelDisBind(ObjectModel obj)
    {
        if (obj == null)
        {
            return;
        }
        RemoveByModel(obj);
        DestroyAnyOrphanIconChildren(obj);
    }

    public static void OnUnitInactiveOrRecycled(Unit unit)
    {
        if (unit == null)
        {
            return;
        }
        RemoveByUnit(unit, exceptModel: null);
    }

    public static void ClearAll()
    {
        foreach (KeyValuePair<ObjectModel, TeacherIconHandle> kvp in sByModel)
        {
            kvp.Value?.DestroyIcon();
        }
        sByModel.Clear();
        sPruneBuffer.Clear();
    }

    public static void LateUpdateAll()
    {
        if (!MonoSingletonT<UnitManager>.IsSingletonActive() ||
            !MonoSingletonT<RoomManager>.IsSingletonActive() ||
            !MonoSingletonT<VoiceManager>.IsSingletonActive())
        {
            if (sByModel.Count > 0)
            {
                ClearAll();
            }
            return;
        }

        UnitManager unitManager = MonoSingletonT<UnitManager>.Instance;
        if (unitManager == null || unitManager.localPlayer == null)
        {
            if (sByModel.Count > 0)
            {
                ClearAll();
            }
            return;
        }

        // Lazily register any already-bound eligible remote teacher. Students are strictly ignored.
        List<Unit> players = unitManager.playerList;
        if (players != null)
        {
            for (int i = 0; i < players.Count; i++)
            {
                Unit player = players[i];
                if (!IsEligibleRemoteTeacher(player))
                {
                    continue;
                }
                ObjectModel model = player.model;
                if (model != null && model.gameObject.activeInHierarchy && !sByModel.ContainsKey(model))
                {
                    EnsureHandle(player, model);
                }
            }
        }

        if (sByModel.Count == 0)
        {
            return;
        }

        // Prune stale, unbound, role-changed, or destroyed handles first.
        sPruneBuffer.Clear();
        foreach (KeyValuePair<ObjectModel, TeacherIconHandle> kvp in sByModel)
        {
            ObjectModel model = kvp.Key;
            TeacherIconHandle handle = kvp.Value;
            if (model == null || handle == null || handle.Root == null ||
                !IsEligibleRemoteTeacher(handle.Unit) ||
                handle.Unit.model != model ||
                !model.gameObject.activeInHierarchy)
            {
                sPruneBuffer.Add(model);
            }
        }

        for (int i = 0; i < sPruneBuffer.Count; i++)
        {
            RemoveByModel(sPruneBuffer[i]);
        }

        if (sByModel.Count == 0)
        {
            return;
        }

        // Reuse the single per-frame voice snapshot shared with VoiceSpeakerPanel.
        RemoteVoiceTracker.EnsureSampled();

        Camera mainCamera = ResolveMainCamera();
        float dt = Mathf.Max(0f, Time.unscaledDeltaTime);

        foreach (KeyValuePair<ObjectModel, TeacherIconHandle> kvp in sByModel)
        {
            TeacherIconHandle handle = kvp.Value;
            if (handle == null || handle.Root == null)
            {
                continue;
            }

            // Defer to vanilla NameLabelComponent whenever the target's name is visible to local.
            if (IsNameVisibleToLocal(handle.Model))
            {
                handle.HideAndReset();
                continue;
            }

            if (!RemoteVoiceTracker.TryGetRemoteLevel(handle.Unit.UID, out float level) || !(level > 0f))
            {
                handle.HideAndReset();
                continue;
            }

            if (mainCamera == null || handle.AnchorTransform == null || !handle.TryBindSprite())
            {
                handle.HideAndReset();
                continue;
            }

            float speed = level > handle.DisplayedLevel ? LevelAttackSpeed : LevelDecaySpeed;
            handle.DisplayedLevel = Mathf.MoveTowards(handle.DisplayedLevel, level, speed * dt);
            handle.FillImage.fillAmount = handle.DisplayedLevel;

            Vector3 worldPos = handle.AnchorTransform.position + Vector3.up * handle.VerticalOffset;
            handle.RootRect.position = worldPos;

            Vector3 lookDir = worldPos - mainCamera.transform.position;
            if (lookDir.sqrMagnitude > 0.0001f)
            {
                handle.RootRect.rotation = Quaternion.LookRotation(lookDir);
            }

            handle.Root.SafeSetActive(true);
        }
    }

    private static bool IsEligibleRemoteTeacher(Unit unit)
    {
        if (unit == null || !unit.isActived || unit.IsDead)
        {
            return false;
        }
        if (!unit.isPlayer || unit.isLocal || unit.isLocalPlayer)
        {
            return false;
        }
        // Strictly restrict to remote teachers; students never enter this standalone path.
        return unit.IsTeacher;
    }

    private static bool IsNameVisibleToLocal(ObjectModel model)
    {
        if (model == null)
        {
            return false;
        }

        Transform namePart = model.GetPart(EUnitPartType.NameLabel);
        if (namePart == null || !namePart.gameObject.activeInHierarchy)
        {
            return false;
        }

        TMP_Text tmp = namePart.GetComponent<TMP_Text>();
        if (tmp != null)
        {
            return tmp.enabled && !string.IsNullOrEmpty(tmp.text);
        }

        return true;
    }

    private static void EnsureHandle(Unit unit, ObjectModel model)
    {
        if (unit == null || model == null || sByModel.ContainsKey(model))
        {
            return;
        }

        DestroyAnyOrphanIconChildren(model);

        Transform parent;
        Transform anchor;
        float verticalOffset;

        Transform headEffect = model.GetPart(EUnitPartType.HeadEffect);
        if (headEffect != null)
        {
            parent = headEffect;
            anchor = headEffect;
            verticalOffset = HeadEffectVerticalOffset;
        }
        else
        {
            Transform headPos = model.GetPart(EUnitPartType.HeadPosition);
            parent = model.transform;
            if (headPos != null)
            {
                anchor = headPos;
                verticalOffset = HeadPositionFallbackOffset;
            }
            else
            {
                anchor = model.transform;
                verticalOffset = RootFallbackOffset;
            }
        }

        int layer = LayerMask.NameToLayer("Player");
        if (layer < 0)
        {
            layer = model.gameObject.layer;
        }

        GameObject rootObj = new GameObject(IconObjectName, typeof(RectTransform), typeof(Canvas), typeof(CanvasRenderer), typeof(Image));
        rootObj.layer = layer;
        rootObj.SetActive(false);

        RectTransform rootRect = rootObj.GetComponent<RectTransform>();
        rootRect.SetParent(parent, worldPositionStays: false);
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.sizeDelta = VoiceIconAssets.OverheadSize;
        rootRect.localPosition = Vector3.zero;
        rootRect.localRotation = Quaternion.identity;
        rootRect.localScale = ComputeNormalizedLocalScale(parent);

        Canvas canvas = rootObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = false;
        canvas.sortingOrder = 0;

        Image bgImage = rootObj.GetComponent<Image>();
        bgImage.type = Image.Type.Simple;
        bgImage.color = VoiceIconAssets.OverheadBgColor;
        bgImage.raycastTarget = false;

        GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fillObj.layer = layer;

        RectTransform fillRect = fillObj.GetComponent<RectTransform>();
        fillRect.SetParent(rootRect, worldPositionStays: false);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.anchoredPosition = Vector2.zero;
        fillRect.sizeDelta = Vector2.zero;
        fillRect.pivot = new Vector2(0.5f, 0.5f);
        fillRect.localRotation = Quaternion.identity;
        fillRect.localScale = VoiceIconAssets.OverheadFillScale;

        Image fillImage = fillObj.GetComponent<Image>();
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Vertical;
        fillImage.fillOrigin = (int)Image.OriginVertical.Bottom;
        fillImage.fillAmount = 0f;
        fillImage.color = VoiceIconAssets.OverheadFillColor;
        fillImage.raycastTarget = false;

        TeacherIconHandle handle = new TeacherIconHandle
        {
            Unit = unit,
            Model = model,
            AnchorTransform = anchor,
            VerticalOffset = verticalOffset,
            Root = rootObj,
            RootRect = rootRect,
            BackgroundImage = bgImage,
            FillImage = fillImage,
            DisplayedLevel = 0f,
            IsSpriteBound = false
        };

        handle.TryBindSprite();
        sByModel[model] = handle;
    }

    private static Vector3 ComputeNormalizedLocalScale(Transform parent)
    {
        if (parent == null)
        {
            return Vector3.one;
        }

        Vector3 parentLossy = parent.lossyScale;
        float sx = Mathf.Abs(parentLossy.x) > 0.0001f ? 1f / Mathf.Abs(parentLossy.x) : 1f;
        float sy = Mathf.Abs(parentLossy.y) > 0.0001f ? 1f / Mathf.Abs(parentLossy.y) : 1f;
        float sz = Mathf.Abs(parentLossy.z) > 0.0001f ? 1f / Mathf.Abs(parentLossy.z) : 1f;
        return new Vector3(sx, sy, sz);
    }

    private static Camera ResolveMainCamera()
    {
        if (MonoSingletonT<SceneManager>.IsSingletonActive())
        {
            Camera cam = MonoSingletonT<SceneManager>.Instance.CameraCtr?.MainCamera;
            if (cam != null)
            {
                return cam;
            }
        }
        return Camera.main;
    }

    private static void RemoveByModel(ObjectModel model)
    {
        if (model == null)
        {
            return;
        }
        if (sByModel.TryGetValue(model, out TeacherIconHandle handle))
        {
            sByModel.Remove(model);
            handle?.DestroyIcon();
        }
    }

    private static void RemoveByUnit(Unit unit, ObjectModel exceptModel)
    {
        if (unit == null || sByModel.Count == 0)
        {
            return;
        }

        sPruneBuffer.Clear();
        foreach (KeyValuePair<ObjectModel, TeacherIconHandle> kvp in sByModel)
        {
            if (kvp.Key != exceptModel && kvp.Value != null && kvp.Value.Unit == unit)
            {
                sPruneBuffer.Add(kvp.Key);
            }
        }

        for (int i = 0; i < sPruneBuffer.Count; i++)
        {
            RemoveByModel(sPruneBuffer[i]);
        }
    }

    private static void DestroyAnyOrphanIconChildren(ObjectModel model)
    {
        if (model == null)
        {
            return;
        }

        Transform[] children = model.GetComponentsInChildren<Transform>(includeInactive: true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform t = children[i];
            if (t != null && t.name == IconObjectName)
            {
                t.gameObject.SetActive(false);
                t.SetParent(null, worldPositionStays: false);
                Object.Destroy(t.gameObject);
            }
        }
    }
}
