using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace VoiceIndicators;

/// <summary>
/// Manages pooled remote speaker rows beside the vanilla local microphone row in <see cref="VoiceSpeakerPanel"/>.
/// </summary>
internal sealed class RemoteSpeakerList : MonoBehaviour
{
    private const float MeterSmoothSpeed = 5f;
    private const float RowVerticalPadding = 4f;
    private const float RankListGap = 12f;

    private static readonly HashSet<RemoteSpeakerList> sInstances = new HashSet<RemoteSpeakerList>();

    private sealed class SpeakerRowEntry
    {
        public ulong Uid;
        public RectTransform Root;
        public Image MeterFill;
        public Text NameText;
        public TMP_Text TmpNameText;
        public float DisplayedLevel;
        public bool IsActive;
        public ulong SpeakOrder;
        public string LastName;

        public void SetName(string value)
        {
            string safe = value ?? string.Empty;
            if (string.Equals(LastName, safe, System.StringComparison.Ordinal))
            {
                return;
            }
            LastName = safe;
            if (NameText != null)
            {
                NameText.text = safe;
            }
            else if (TmpNameText != null)
            {
                TmpNameText.text = safe;
            }
        }

        public void HideAndReset(bool clearName)
        {
            IsActive = false;
            DisplayedLevel = 0f;
            if (MeterFill != null)
            {
                MeterFill.fillAmount = 0f;
            }
            if (clearName)
            {
                SetName(string.Empty);
                Uid = 0uL;
                SpeakOrder = 0uL;
            }
            if (Root != null)
            {
                Root.gameObject.SafeSetActive(false);
            }
        }
    }

    private readonly Dictionary<ulong, SpeakerRowEntry> mRowsByUid = new Dictionary<ulong, SpeakerRowEntry>(16);
    private readonly Stack<SpeakerRowEntry> mFreePool = new Stack<SpeakerRowEntry>(16);
    private readonly List<ulong> mRemoveBuffer = new List<ulong>(16);
    private readonly List<SpeakerRowEntry> mActiveSortBuffer = new List<SpeakerRowEntry>(16);

    private RectTransform mPanelRect;
    private RectTransform mRankListRect;
    private float mDefaultPanelX;
    private bool mTemplateMeasured;
    private Vector2 mBaseAnchoredPosition;
    private float mRowStride = 58f;
    private string mMeterFillRelativePath;
    private ulong mNextSpeakOrder;

    public static RemoteSpeakerList GetOrCreate(VoiceSpeakerPanel panel)
    {
        if (panel == null)
        {
            return null;
        }
        RemoteSpeakerList list = panel.GetComponent<RemoteSpeakerList>();
        if (list == null)
        {
            list = panel.gameObject.AddComponent<RemoteSpeakerList>();
        }
        return list;
    }

    public static void HideAllInstances()
    {
        foreach (RemoteSpeakerList instance in sInstances)
        {
            if (instance != null)
            {
                instance.HideAll(clearAssignments: true);
            }
        }
    }

    private void Awake()
    {
        sInstances.Add(this);
        mPanelRect = (RectTransform)transform;
        mDefaultPanelX = mPanelRect.anchoredPosition.x;
        UIBattleMainView battleView = GetComponentInParent<UIBattleMainView>(includeInactive: true);
        if (battleView != null && battleView.rankListCtrl != null)
        {
            mRankListRect = battleView.rankListCtrl.transform as RectTransform;
        }
    }

    private void LateUpdate()
    {
        if (mRankListRect == null)
        {
            return;
        }

        Vector2 position = mPanelRect.anchoredPosition;
        float targetX = mDefaultPanelX;
        if (mRankListRect.gameObject.activeInHierarchy)
        {
            Transform parent = mPanelRect.parent;
            Vector3 rankRight = mRankListRect.TransformPoint(new Vector3(mRankListRect.rect.xMax, 0f));
            Vector3 panelLeft = mPanelRect.TransformPoint(new Vector3(mPanelRect.rect.xMin, 0f));
            float defaultLeft = parent.InverseTransformPoint(panelLeft).x - (position.x - mDefaultPanelX);
            float rankRightWithGap = parent.InverseTransformPoint(rankRight).x + RankListGap;
            targetX += Mathf.Max(0f, rankRightWithGap - defaultLeft);
        }

        if (!Mathf.Approximately(position.x, targetX))
        {
            position.x = targetX;
            mPanelRect.anchoredPosition = position;
        }
    }

    private void OnDisable()
    {
        HideAll(clearAssignments: true);
    }

    private void OnDestroy()
    {
        sInstances.Remove(this);
        mRowsByUid.Clear();
        mFreePool.Clear();
        mRemoveBuffer.Clear();
        mActiveSortBuffer.Clear();
    }

    public void PrepareTemplate(RectTransform speakerRow, Image meterFill)
    {
        VoiceIconAssets.CaptureFromSpeakerPanel(meterFill);
        if (mTemplateMeasured || speakerRow == null)
        {
            return;
        }

        mTemplateMeasured = true;
        mBaseAnchoredPosition = speakerRow.anchoredPosition;
        mMeterFillRelativePath = BuildRelativePath(speakerRow, meterFill != null ? meterFill.transform : null);

        float rowHeight = Mathf.Abs(speakerRow.sizeDelta.y);
        if (rowHeight <= 1f)
        {
            rowHeight = speakerRow.rect.height;
        }

        float meterHeight = 0f;
        if (meterFill != null && meterFill.transform.parent is RectTransform meterRect)
        {
            meterHeight = Mathf.Abs(meterRect.sizeDelta.y);
            if (meterHeight <= 1f)
            {
                meterHeight = meterRect.rect.height;
            }
        }

        float visualHeight = Mathf.Max(rowHeight, meterHeight);
        if (visualHeight > 1f)
        {
            mRowStride = visualHeight + RowVerticalPadding;
        }
    }

    public void Refresh(RectTransform speakerRow, Image templateMeterFill)
    {
        if (speakerRow == null || speakerRow.parent == null)
        {
            HideAll(clearAssignments: true);
            return;
        }

        PrepareTemplate(speakerRow, templateMeterFill);

        if (!MonoSingletonT<UnitManager>.IsSingletonActive() ||
            MonoSingletonT<UnitManager>.Instance.localPlayer == null ||
            !MonoSingletonT<VoiceManager>.IsSingletonActive() ||
            !MonoSingletonT<RoomManager>.IsSingletonActive())
        {
            HideAll(clearAssignments: true);
            return;
        }

        RemoteVoiceTracker.EnsureSampled();
        IReadOnlyDictionary<ulong, RemoteVoiceEntry> activeVoices = RemoteVoiceTracker.ActiveByUid;
        float dt = Mathf.Max(0f, Time.unscaledDeltaTime);

        mActiveSortBuffer.Clear();

        foreach (KeyValuePair<ulong, RemoteVoiceEntry> kvp in activeVoices)
        {
            RemoteVoiceEntry voice = kvp.Value;
            SpeakerRowEntry row = GetOrCreateRow(voice.Uid, speakerRow, templateMeterFill);
            if (row == null || row.Root == null)
            {
                continue;
            }

            if (!row.IsActive)
            {
                row.IsActive = true;
                row.SpeakOrder = ++mNextSpeakOrder;
                row.DisplayedLevel = 0f;
            }

            string displayName = voice.Unit != null ? voice.Unit.GetPlayerUnitName() : string.Empty;
            if (!string.IsNullOrEmpty(displayName) || string.IsNullOrEmpty(row.LastName))
            {
                row.SetName(displayName);
            }

            row.DisplayedLevel = Mathf.MoveTowards(row.DisplayedLevel, voice.Level, dt * MeterSmoothSpeed);
            if (row.MeterFill != null)
            {
                row.MeterFill.fillAmount = row.DisplayedLevel;
            }

            row.Root.gameObject.SafeSetActive(true);
            mActiveSortBuffer.Add(row);
        }

        // Collapse stopped / muted / departed rows; reclaim rows whose player left the room.
        mRemoveBuffer.Clear();
        UnitManager unitManager = MonoSingletonT<UnitManager>.Instance;
        foreach (KeyValuePair<ulong, SpeakerRowEntry> kvp in mRowsByUid)
        {
            ulong uid = kvp.Key;
            SpeakerRowEntry row = kvp.Value;
            if (row == null || row.Root == null)
            {
                mRemoveBuffer.Add(uid);
                continue;
            }

            if (activeVoices.ContainsKey(uid))
            {
                continue;
            }

            Unit unit = unitManager.GetUnitByUID(uid);
            bool stillInRoom = unit != null && unit.isActived && !unit.IsDead && unit.isPlayer && !unit.isLocal && !unit.isLocalPlayer;
            row.HideAndReset(clearName: !stillInRoom);
            if (!stillInRoom)
            {
                mRemoveBuffer.Add(uid);
                mFreePool.Push(row);
            }
        }

        for (int i = 0; i < mRemoveBuffer.Count; i++)
        {
            mRowsByUid.Remove(mRemoveBuffer[i]);
        }

        if (mActiveSortBuffer.Count == 0)
        {
            return;
        }

        mActiveSortBuffer.Sort(CompareActiveRows);

        int slotIndex = speakerRow.gameObject.activeSelf ? 1 : 0;
        for (int i = 0; i < mActiveSortBuffer.Count; i++)
        {
            SpeakerRowEntry row = mActiveSortBuffer[i];
            row.Root.anchoredPosition = new Vector2(mBaseAnchoredPosition.x, mBaseAnchoredPosition.y - slotIndex * mRowStride);
            slotIndex++;
        }
    }

    public void HideAll(bool clearAssignments)
    {
        foreach (KeyValuePair<ulong, SpeakerRowEntry> kvp in mRowsByUid)
        {
            SpeakerRowEntry row = kvp.Value;
            if (row == null)
            {
                continue;
            }
            row.HideAndReset(clearName: clearAssignments);
            if (clearAssignments && row.Root != null)
            {
                mFreePool.Push(row);
            }
        }

        if (clearAssignments)
        {
            mRowsByUid.Clear();
        }
        mActiveSortBuffer.Clear();
        mRemoveBuffer.Clear();
    }

    private SpeakerRowEntry GetOrCreateRow(ulong uid, RectTransform templateRow, Image templateMeterFill)
    {
        if (mRowsByUid.TryGetValue(uid, out SpeakerRowEntry existing) && existing != null && existing.Root != null)
        {
            return existing;
        }

        SpeakerRowEntry row = null;
        while (mFreePool.Count > 0 && row == null)
        {
            SpeakerRowEntry candidate = mFreePool.Pop();
            if (candidate != null && candidate.Root != null)
            {
                row = candidate;
            }
        }

        if (row == null)
        {
            row = InstantiateRowFromTemplate(templateRow, templateMeterFill);
            if (row == null)
            {
                return null;
            }
        }

        row.Uid = uid;
        row.IsActive = false;
        row.DisplayedLevel = 0f;
        row.SetName(string.Empty);
        if (row.MeterFill != null)
        {
            row.MeterFill.fillAmount = 0f;
        }
        row.Root.name = $"RemoteSpeaker_{uid}";
        mRowsByUid[uid] = row;
        return row;
    }

    private SpeakerRowEntry InstantiateRowFromTemplate(RectTransform templateRow, Image templateMeterFill)
    {
        RectTransform clone = Object.Instantiate(templateRow, templateRow.parent, worldPositionStays: false);
        if (clone == null)
        {
            return null;
        }

        clone.localScale = templateRow.localScale;
        clone.localRotation = templateRow.localRotation;
        clone.anchorMin = templateRow.anchorMin;
        clone.anchorMax = templateRow.anchorMax;
        clone.pivot = templateRow.pivot;
        clone.sizeDelta = templateRow.sizeDelta;
        clone.anchoredPosition = mBaseAnchoredPosition;

        Image fill = FindClonedMeterFill(clone, templateMeterFill);
        if (fill != null)
        {
            fill.fillAmount = 0f;
        }

        Text legacyText = clone.Find("PlayerID")?.GetComponent<Text>() ?? clone.GetComponentInChildren<Text>(includeInactive: true);
        TMP_Text tmpText = null;
        if (legacyText != null)
        {
            legacyText.supportRichText = true;
            legacyText.text = string.Empty;
        }
        else
        {
            tmpText = clone.Find("PlayerID")?.GetComponent<TMP_Text>() ?? clone.GetComponentInChildren<TMP_Text>(includeInactive: true);
            if (tmpText != null)
            {
                tmpText.richText = true;
                tmpText.text = string.Empty;
            }
        }

        clone.gameObject.SafeSetActive(false);

        return new SpeakerRowEntry
        {
            Root = clone,
            MeterFill = fill,
            NameText = legacyText,
            TmpNameText = tmpText,
            LastName = string.Empty
        };
    }

    private Image FindClonedMeterFill(RectTransform clone, Image templateMeterFill)
    {
        if (!string.IsNullOrEmpty(mMeterFillRelativePath))
        {
            Transform found = clone.Find(mMeterFillRelativePath);
            if (found != null)
            {
                Image img = found.GetComponent<Image>();
                if (img != null)
                {
                    return img;
                }
            }
        }

        Image[] images = clone.GetComponentsInChildren<Image>(includeInactive: true);
        for (int i = 0; i < images.Length; i++)
        {
            if (images[i] != null && images[i].type == Image.Type.Filled)
            {
                return images[i];
            }
        }

        if (templateMeterFill != null)
        {
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] != null && images[i].name == templateMeterFill.name)
                {
                    return images[i];
                }
            }
        }

        return null;
    }

    private static string BuildRelativePath(Transform root, Transform target)
    {
        if (root == null || target == null)
        {
            return null;
        }
        if (target == root)
        {
            return string.Empty;
        }

        List<string> segments = new List<string>(4);
        Transform current = target;
        while (current != null && current != root)
        {
            segments.Add(current.name);
            current = current.parent;
        }

        if (current != root)
        {
            return null;
        }

        segments.Reverse();
        return string.Join("/", segments);
    }

    private static int CompareActiveRows(SpeakerRowEntry a, SpeakerRowEntry b)
    {
        int cmp = a.SpeakOrder.CompareTo(b.SpeakOrder);
        if (cmp != 0)
        {
            return cmp;
        }
        return a.Uid.CompareTo(b.Uid);
    }
}
