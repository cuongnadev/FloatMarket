using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Segmented, pooled Tide Progress Bar attached to Panel_TideGauge.
  /// Binds directly to scene-authored UI hierarchy so layout, sprites, and typography
  /// can be tuned in the Unity Scene view and Inspector, while pooling dynamic segments at runtime.
  /// </summary>
  [DisallowMultipleComponent]
  public sealed class TideProgressBarView : MonoBehaviour
  {
    private sealed class SegmentSlot
    {
      public GameObject Root;
      public RectTransform RootRect;
      public Image BgImage;
      public RectTransform FillRect;
      public Image FillImage;
    }

    private const int UiLayer = 5;

    [Header("Scene UI References (Editable in Inspector)")]
    [SerializeField] private RectTransform segmentsRoot;
    [SerializeField] private RectTransform phaseSplitRect;
    [SerializeField] private Image phaseSplitImage;
    [SerializeField] private RectTransform playheadRect;
    [SerializeField] private Image playheadGlowImage;
    [SerializeField] private TMP_Text txtCycleRatio;
    [SerializeField] private Sprite segmentSprite;

    [Header("Tide Palette & Notch Spacing")]
    [SerializeField] private Color colorHighBase = new Color(0.604f, 0.816f, 0.847f, 1f);
    [SerializeField] private Color colorHighDone = new Color(0.094f, 0.490f, 0.557f, 1f);
    [SerializeField] private Color colorHighActive = new Color(0.133f, 0.698f, 0.776f, 1f);
    [SerializeField] private Color colorLowBase = new Color(0.922f, 0.761f, 0.565f, 1f);
    [SerializeField] private Color colorLowDone = new Color(0.776f, 0.388f, 0.094f, 1f);
    [SerializeField] private Color colorLowActive = new Color(0.925f, 0.545f, 0.161f, 1f);
    [SerializeField] private Color colorGlowHigh = new Color(0.18f, 0.84f, 0.93f, 1f);
    [SerializeField] private Color colorGlowLow = new Color(0.98f, 0.64f, 0.18f, 1f);
    [SerializeField] private float segmentGapNormal = 6f;
    [SerializeField] private float segmentGapCompact = 4f;
    [SerializeField] private float segmentGapTight = 2.5f;

    private static readonly Color FallbackColorBorder = new Color(0.231f, 0.165f, 0.118f, 1f);
    private static readonly Color FallbackColorTrackBg = new Color(0.886f, 0.820f, 0.675f, 1f);
    private static readonly Color FallbackColorCyclePillBg = new Color(0.902f, 0.831f, 0.682f, 0.96f);
    private static readonly Color FallbackColorPhaseSplit = new Color(0.231f, 0.165f, 0.118f, 0.88f);
    private static readonly Color FallbackColorPlayheadFrame = new Color(0.176f, 0.129f, 0.094f, 1f);
    private static readonly Color FallbackColorPlayheadCore = new Color(1.000f, 0.984f, 0.949f, 1f);

    private readonly List<SegmentSlot> _pool = new List<SegmentSlot>(8);

    private bool _initialized;
    private TMP_Text _referenceText;
    private int _configuredPeriod = -1;
    private int _configuredHigh = -1;

    /// <summary>
    /// Returns the attached TideProgressBarView or adds one and binds its UI hierarchy once.
    /// </summary>
    public static TideProgressBarView EnsureAttached(GameObject panelTideGauge, TMP_Text txtTide)
    {
      if (panelTideGauge == null) return null;

      if (!panelTideGauge.TryGetComponent(out TideProgressBarView view))
      {
        view = panelTideGauge.AddComponent<TideProgressBarView>();
      }

      view.InitializeUi(txtTide);
      return view;
    }

    private void Awake()
    {
      EnsureNestedCanvas();
    }

    private void EnsureNestedCanvas()
    {
      if (!TryGetComponent<Canvas>(out _))
      {
        Canvas nested = gameObject.AddComponent<Canvas>();
        nested.overrideSorting = false;
      }
    }

    public void InitializeUi(TMP_Text txtTide)
    {
      if (_initialized && segmentsRoot != null) return;

      EnsureNestedCanvas();

      _referenceText = txtTide != null ? txtTide : GetComponentInChildren<TMP_Text>(true);
      BindSceneReferencesIfNeeded();

      if (segmentsRoot != null)
      {
        // Scene-authored hierarchy exists: adopt its segments cleanly without overriding Inspector transforms
        AdoptExistingSceneSegments();
      }
      else
      {
        // Defensive fallback for bare/un-migrated scenes
        BuildFallbackUi(_referenceText);
      }

      _initialized = true;
    }

    /// <summary>
    /// Configures the bar for any cycle length and High/Low split with pooled segment reuse.
    /// </summary>
    public void Configure(int period, int high)
    {
      if (!_initialized || segmentsRoot == null)
      {
        InitializeUi(_referenceText);
      }

      int safePeriod = Mathf.Max(1, period);
      int safeHigh = Mathf.Clamp(high, 0, safePeriod);

      if (_configuredPeriod == safePeriod && _configuredHigh == safeHigh)
      {
        SetTimeline(0, 0f, isIdle: true);
        return;
      }

      _configuredPeriod = safePeriod;
      _configuredHigh = safeHigh;

      EnsurePoolCapacity(safePeriod);

      float gapPx = safePeriod <= 6 ? segmentGapNormal : (safePeriod <= 10 ? segmentGapCompact : segmentGapTight);
      float halfGap = gapPx * 0.5f;

      for (int i = 0; i < _pool.Count; i++)
      {
        SegmentSlot slot = _pool[i];
        bool active = i < safePeriod;
        if (slot.Root != null && slot.Root.activeSelf != active)
        {
          slot.Root.SetActive(active);
        }

        if (!active) continue;

        float xMin = i / (float)safePeriod;
        float xMax = (i + 1) / (float)safePeriod;

        slot.RootRect.anchorMin = new Vector2(xMin, 0f);
        slot.RootRect.anchorMax = new Vector2(xMax, 1f);
        slot.RootRect.offsetMin = new Vector2(i == 0 ? 0f : halfGap, 0f);
        slot.RootRect.offsetMax = new Vector2(i == safePeriod - 1 ? 0f : -halfGap, 0f);

        bool isHighSeg = TideTimelineMath.IsHighTideSegment(i, safeHigh);
        slot.BgImage.color = isHighSeg ? colorHighBase : colorLowBase;
      }

      if (phaseSplitRect != null)
      {
        bool showSplit = safeHigh > 0 && safeHigh < safePeriod;
        phaseSplitRect.gameObject.SetActive(showSplit);
        if (showSplit)
        {
          float splitX = safeHigh / (float)safePeriod;
          phaseSplitRect.anchorMin = new Vector2(splitX, 0f);
          phaseSplitRect.anchorMax = new Vector2(splitX, 1f);
          phaseSplitRect.anchoredPosition = Vector2.zero;
        }
        phaseSplitRect.SetAsLastSibling();
      }

      if (playheadRect != null)
      {
        playheadRect.SetAsLastSibling();
      }

      if (txtCycleRatio != null)
      {
        txtCycleRatio.text = $"<color=#1A6B78>{safeHigh}</color><color=#7A614B>/</color><color=#2D2118>{safePeriod}</color>";
      }

      SetTimeline(0, 0f, isIdle: true);
    }

    /// <summary>
    /// Updates smooth playhead position and per-segment fill with zero heap allocations.
    /// </summary>
    public void SetTimeline(int activeTick, float subTickProgress, bool isIdle)
    {
      if (!_initialized || _configuredPeriod <= 0) return;

      TideTimelineState state = TideTimelineMath.Evaluate(
        _configuredPeriod,
        _configuredHigh,
        activeTick,
        subTickProgress,
        isIdle);

      for (int i = 0; i < _configuredPeriod && i < _pool.Count; i++)
      {
        SegmentSlot slot = _pool[i];
        float fill = TideTimelineMath.GetSegmentFill(in state, i);
        bool showFill = fill > 0.002f;

        if (slot.FillImage.enabled != showFill)
        {
          slot.FillImage.enabled = showFill;
        }

        if (!showFill) continue;

        slot.FillRect.anchorMax = new Vector2(fill, 1f);

        bool isHighSeg = TideTimelineMath.IsHighTideSegment(i, _configuredHigh);
        bool isActiveSeg = !state.IsIdle && i == state.ActiveSegmentIndex;

        slot.FillImage.color = isHighSeg
          ? (isActiveSeg ? colorHighActive : colorHighDone)
          : (isActiveSeg ? colorLowActive : colorLowDone);
      }

      if (playheadRect != null)
      {
        Vector2 anchor = new Vector2(state.NormalizedPosition, 0.5f);
        playheadRect.anchorMin = anchor;
        playheadRect.anchorMax = anchor;
        playheadRect.anchoredPosition = Vector2.zero;
      }

      if (playheadGlowImage != null)
      {
        Color glow = state.IsHighTide ? colorGlowHigh : colorGlowLow;
        glow.a = state.IsIdle ? 0.32f : 0.62f;
        playheadGlowImage.color = glow;
      }
    }

    private void BindSceneReferencesIfNeeded()
    {
      if (segmentsRoot == null)
      {
        Transform segTr = transform.Find("TideProgressBar/SegmentsRoot");
        if (segTr is RectTransform segRt) segmentsRoot = segRt;
      }

      if (segmentsRoot != null)
      {
        if (phaseSplitRect == null)
        {
          Transform splitTr = segmentsRoot.Find("Img_PhaseSplit");
          if (splitTr is RectTransform splitRt) phaseSplitRect = splitRt;
        }

        if (phaseSplitImage == null && phaseSplitRect != null)
        {
          phaseSplitImage = phaseSplitRect.GetComponent<Image>();
        }

        if (playheadRect == null)
        {
          Transform headTr = segmentsRoot.Find("Rt_Playhead");
          if (headTr is RectTransform headRt) playheadRect = headRt;
        }

        if (playheadGlowImage == null && playheadRect != null)
        {
          Transform glowTr = playheadRect.Find("Img_PlayheadGlow");
          if (glowTr != null) playheadGlowImage = glowTr.GetComponent<Image>();
        }
      }

      if (txtCycleRatio == null)
      {
        Transform ratioTr = transform.Find("Badge_TideCycle/Txt_CycleRatio");
        if (ratioTr != null) txtCycleRatio = ratioTr.GetComponent<TMP_Text>();
      }
    }

    private void AdoptExistingSceneSegments()
    {
      _pool.Clear();
      for (int i = 0; i < segmentsRoot.childCount; i++)
      {
        Transform child = segmentsRoot.GetChild(i);
        if (!child.name.StartsWith("Seg_")) continue;

        if (!(child is RectTransform rootRt)) continue;
        Image bgImg = child.GetComponent<Image>();
        Transform fillTr = child.Find("Fill");
        if (bgImg == null || !(fillTr is RectTransform fillRt)) continue;
        Image fillImg = fillTr.GetComponent<Image>();
        if (fillImg == null) continue;

        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;
        fillRt.pivot = new Vector2(0f, 0.5f);

        _pool.Add(new SegmentSlot
        {
          Root = child.gameObject,
          RootRect = rootRt,
          BgImage = bgImg,
          FillRect = fillRt,
          FillImage = fillImg
        });
      }
    }

    private void EnsurePoolCapacity(int requiredCount)
    {
      while (_pool.Count < requiredCount)
      {
        int idx = _pool.Count;
        if (_pool.Count > 0 && _pool[0].Root != null)
        {
          GameObject clone = Instantiate(_pool[0].Root, segmentsRoot);
          clone.name = $"Seg_{idx}";
          RectTransform rootRt = clone.GetComponent<RectTransform>();
          Image bgImg = clone.GetComponent<Image>();
          Transform fillTr = clone.transform.Find("Fill");
          RectTransform fillRt = fillTr.GetComponent<RectTransform>();
          Image fillImg = fillTr.GetComponent<Image>();

          fillRt.anchorMin = Vector2.zero;
          fillRt.anchorMax = Vector2.one;
          fillRt.offsetMin = Vector2.zero;
          fillRt.offsetMax = Vector2.zero;
          fillRt.pivot = new Vector2(0f, 0.5f);

          _pool.Add(new SegmentSlot
          {
            Root = clone,
            RootRect = rootRt,
            BgImage = bgImg,
            FillRect = fillRt,
            FillImage = fillImg
          });
        }
        else
        {
          _pool.Add(CreateFallbackSegment(idx));
        }
      }
    }

    private SegmentSlot CreateFallbackSegment(int idx)
    {
      Sprite spr = segmentSprite != null ? segmentSprite : ProceduralUiSprites.RoundedPill;

      var rootGo = new GameObject($"Seg_{idx}", typeof(RectTransform));
      rootGo.layer = UiLayer;
      RectTransform rootRt = rootGo.GetComponent<RectTransform>();
      rootRt.SetParent(segmentsRoot, worldPositionStays: false);

      Image bgImg = rootGo.AddComponent<Image>();
      bgImg.sprite = spr;
      bgImg.type = Image.Type.Sliced;
      bgImg.pixelsPerUnitMultiplier = 2.8f;
      bgImg.raycastTarget = false;

      var fillGo = new GameObject("Fill", typeof(RectTransform));
      fillGo.layer = UiLayer;
      RectTransform fillRt = fillGo.GetComponent<RectTransform>();
      fillRt.SetParent(rootRt, worldPositionStays: false);
      fillRt.anchorMin = Vector2.zero;
      fillRt.anchorMax = Vector2.one;
      fillRt.offsetMin = Vector2.zero;
      fillRt.offsetMax = Vector2.zero;
      fillRt.pivot = new Vector2(0f, 0.5f);

      Image fillImg = fillGo.AddComponent<Image>();
      fillImg.sprite = spr;
      fillImg.type = Image.Type.Sliced;
      fillImg.pixelsPerUnitMultiplier = 2.8f;
      fillImg.raycastTarget = false;

      return new SegmentSlot
      {
        Root = rootGo,
        RootRect = rootRt,
        BgImage = bgImg,
        FillRect = fillRt,
        FillImage = fillImg
      };
    }

    private void BuildFallbackUi(TMP_Text txtTide)
    {
      if (transform is RectTransform panelRt)
      {
        panelRt.anchorMin = Vector2.zero;
        panelRt.anchorMax = Vector2.zero;
        panelRt.anchoredPosition = new Vector2(239f, 225f);
        panelRt.sizeDelta = new Vector2(454f, 134f);
      }

      if (TryGetComponent(out Image panelImg) && panelImg.sprite != null && panelImg.sprite.border.sqrMagnitude > 1f)
      {
        panelImg.type = Image.Type.Sliced;
        panelImg.pixelsPerUnitMultiplier = 2.45f;
      }

      Transform iconTr = transform.Find("Icon_Tide");
      if (iconTr is RectTransform iconRt)
      {
        iconRt.anchorMin = new Vector2(0f, 1f);
        iconRt.anchorMax = new Vector2(0f, 1f);
        iconRt.pivot = new Vector2(0.5f, 0.5f);
        iconRt.anchoredPosition = new Vector2(50f, -48f);
        iconRt.sizeDelta = new Vector2(38f, 38f);
      }

      if (txtTide != null && txtTide.transform is RectTransform txtRt)
      {
        txtRt.anchorMin = new Vector2(0f, 1f);
        txtRt.anchorMax = new Vector2(1f, 1f);
        txtRt.pivot = new Vector2(0.5f, 1f);
        txtRt.anchoredPosition = new Vector2(-23f, -28f);
        txtRt.sizeDelta = new Vector2(-200f, 40f);
        txtTide.enableAutoSizing = true;
        txtTide.fontSizeMin = 20f;
        txtTide.fontSizeMax = 30f;
        txtTide.fontSize = 30f;
        txtTide.alignment = TextAlignmentOptions.MidlineLeft;
      }

      Sprite pillSpr = segmentSprite != null ? segmentSprite : ProceduralUiSprites.RoundedPill;

      RectTransform badgeRt = EnsureChildRect(transform, "Badge_TideCycle");
      badgeRt.anchorMin = new Vector2(1f, 1f);
      badgeRt.anchorMax = new Vector2(1f, 1f);
      badgeRt.pivot = new Vector2(1f, 0.5f);
      badgeRt.anchoredPosition = new Vector2(-31f, -48f);
      badgeRt.sizeDelta = new Vector2(84f, 34f);

      Image badgeImg = badgeRt.GetComponent<Image>() ?? badgeRt.gameObject.AddComponent<Image>();
      badgeImg.sprite = pillSpr;
      badgeImg.type = Image.Type.Sliced;
      badgeImg.pixelsPerUnitMultiplier = 2.2f;
      badgeImg.color = FallbackColorCyclePillBg;
      badgeImg.raycastTarget = false;

      RectTransform ratioRt = EnsureChildRect(badgeRt, "Txt_CycleRatio");
      StretchFull(ratioRt);
      ratioRt.offsetMin = new Vector2(4f, 2f);
      ratioRt.offsetMax = new Vector2(-4f, -2f);
      txtCycleRatio = ratioRt.GetComponent<TMP_Text>() ?? ratioRt.gameObject.AddComponent<TextMeshProUGUI>();
      if (txtTide != null && txtTide.font != null)
      {
        txtCycleRatio.font = txtTide.font;
        if (txtTide.fontSharedMaterial != null) txtCycleRatio.fontSharedMaterial = txtTide.fontSharedMaterial;
      }
      txtCycleRatio.fontSize = 24f;
      txtCycleRatio.enableAutoSizing = true;
      txtCycleRatio.fontSizeMin = 18f;
      txtCycleRatio.fontSizeMax = 24f;
      txtCycleRatio.fontStyle = FontStyles.Bold;
      txtCycleRatio.alignment = TextAlignmentOptions.Center;
      txtCycleRatio.richText = true;
      txtCycleRatio.raycastTarget = false;

      RectTransform barRt = EnsureChildRect(transform, "TideProgressBar");
      barRt.anchorMin = new Vector2(0f, 0f);
      barRt.anchorMax = new Vector2(1f, 0f);
      barRt.pivot = new Vector2(0.5f, 0f);
      barRt.offsetMin = new Vector2(31f, 26f);
      barRt.offsetMax = new Vector2(-31f, 62f);

      RectTransform borderRt = EnsureChildRect(barRt, "Img_TrackBorder");
      StretchFull(borderRt);
      Image borderImg = borderRt.GetComponent<Image>() ?? borderRt.gameObject.AddComponent<Image>();
      borderImg.sprite = pillSpr;
      borderImg.type = Image.Type.Sliced;
      borderImg.pixelsPerUnitMultiplier = 2.2f;
      borderImg.color = FallbackColorBorder;
      borderImg.raycastTarget = false;

      RectTransform trackRt = EnsureChildRect(barRt, "Img_TrackBg");
      StretchFull(trackRt);
      trackRt.offsetMin = new Vector2(3f, 3f);
      trackRt.offsetMax = new Vector2(-3f, -3f);
      Image trackImg = trackRt.GetComponent<Image>() ?? trackRt.gameObject.AddComponent<Image>();
      trackImg.sprite = pillSpr;
      trackImg.type = Image.Type.Sliced;
      trackImg.pixelsPerUnitMultiplier = 2.4f;
      trackImg.color = FallbackColorTrackBg;
      trackImg.raycastTarget = false;

      segmentsRoot = EnsureChildRect(barRt, "SegmentsRoot");
      StretchFull(segmentsRoot);
      segmentsRoot.offsetMin = new Vector2(5f, 5f);
      segmentsRoot.offsetMax = new Vector2(-5f, -5f);

      phaseSplitRect = EnsureChildRect(segmentsRoot, "Img_PhaseSplit");
      phaseSplitRect.anchorMin = new Vector2(0.5f, 0f);
      phaseSplitRect.anchorMax = new Vector2(0.5f, 1f);
      phaseSplitRect.pivot = new Vector2(0.5f, 0.5f);
      phaseSplitRect.anchoredPosition = Vector2.zero;
      phaseSplitRect.sizeDelta = new Vector2(4f, 6f);
      phaseSplitImage = phaseSplitRect.GetComponent<Image>() ?? phaseSplitRect.gameObject.AddComponent<Image>();
      phaseSplitImage.sprite = pillSpr;
      phaseSplitImage.type = Image.Type.Sliced;
      phaseSplitImage.pixelsPerUnitMultiplier = 6f;
      phaseSplitImage.color = FallbackColorPhaseSplit;
      phaseSplitImage.raycastTarget = false;

      playheadRect = EnsureChildRect(segmentsRoot, "Rt_Playhead");
      playheadRect.anchorMin = new Vector2(0.25f, 0.5f);
      playheadRect.anchorMax = new Vector2(0.25f, 0.5f);
      playheadRect.pivot = new Vector2(0.5f, 0.5f);
      playheadRect.anchoredPosition = Vector2.zero;
      playheadRect.sizeDelta = new Vector2(12f, 40f);

      RectTransform glowRt = EnsureChildRect(playheadRect, "Img_PlayheadGlow");
      glowRt.anchorMin = new Vector2(0.5f, 0.5f);
      glowRt.anchorMax = new Vector2(0.5f, 0.5f);
      glowRt.pivot = new Vector2(0.5f, 0.5f);
      glowRt.anchoredPosition = Vector2.zero;
      glowRt.sizeDelta = new Vector2(32f, 40f);
      playheadGlowImage = glowRt.GetComponent<Image>() ?? glowRt.gameObject.AddComponent<Image>();
      playheadGlowImage.sprite = ProceduralUiSprites.SoftDisc;
      playheadGlowImage.color = colorGlowHigh;
      playheadGlowImage.raycastTarget = false;

      RectTransform frameRt = EnsureChildRect(playheadRect, "Img_PlayheadFrame");
      frameRt.anchorMin = new Vector2(0.5f, 0.5f);
      frameRt.anchorMax = new Vector2(0.5f, 0.5f);
      frameRt.pivot = new Vector2(0.5f, 0.5f);
      frameRt.anchoredPosition = Vector2.zero;
      frameRt.sizeDelta = new Vector2(12f, 40f);
      Image frameImg = frameRt.GetComponent<Image>() ?? frameRt.gameObject.AddComponent<Image>();
      frameImg.sprite = pillSpr;
      frameImg.type = Image.Type.Sliced;
      frameImg.pixelsPerUnitMultiplier = 3.5f;
      frameImg.color = FallbackColorPlayheadFrame;
      frameImg.raycastTarget = false;

      RectTransform coreRt = EnsureChildRect(playheadRect, "Img_PlayheadCore");
      coreRt.anchorMin = new Vector2(0.5f, 0.5f);
      coreRt.anchorMax = new Vector2(0.5f, 0.5f);
      coreRt.pivot = new Vector2(0.5f, 0.5f);
      coreRt.anchoredPosition = Vector2.zero;
      coreRt.sizeDelta = new Vector2(6f, 30f);
      Image coreImg = coreRt.GetComponent<Image>() ?? coreRt.gameObject.AddComponent<Image>();
      coreImg.sprite = pillSpr;
      coreImg.type = Image.Type.Sliced;
      coreImg.pixelsPerUnitMultiplier = 5.5f;
      coreImg.color = FallbackColorPlayheadCore;
      coreImg.raycastTarget = false;
    }

    private static RectTransform EnsureChildRect(Transform parent, string name)
    {
      Transform existing = parent.Find(name);
      if (existing != null)
      {
        return existing.GetComponent<RectTransform>() ?? existing.gameObject.AddComponent<RectTransform>();
      }

      var go = new GameObject(name, typeof(RectTransform));
      go.layer = UiLayer;
      RectTransform rt = go.GetComponent<RectTransform>();
      rt.SetParent(parent, worldPositionStays: false);
      return rt;
    }

    private static void StretchFull(RectTransform rt)
    {
      rt.anchorMin = Vector2.zero;
      rt.anchorMax = Vector2.one;
      rt.pivot = new Vector2(0.5f, 0.5f);
      rt.offsetMin = Vector2.zero;
      rt.offsetMax = Vector2.zero;
    }
  }
}
