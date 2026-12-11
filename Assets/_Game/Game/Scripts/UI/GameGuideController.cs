using System.Collections;
using GheGame.Game.Audio;
using GheGame.Game.Board;
using GheGame.Game.Gameplay;
using GheGame.Game.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  /// <summary>
  /// 3-Tab Game Guide popup with illustrated sprites and smooth scrolling (U3):
  /// - Tab 0 (Basics): auto-opens once upon first entering w1-01.
  /// - Tab 1 (Tides): auto-opens once upon first entering w1-06.
  /// - Tab 2 (Anchor): auto-opens once upon first entering w1-08.
  /// - Players can tap Btn_Guide (?) at top-right anytime to revisit all 3 tabs.
  /// - While open, GameGuideController.IsOpen == true pauses path drawing, shortcuts, and the tutorial hand.
  /// </summary>
  public sealed class GameGuideController : MonoBehaviour
  {
    private const string PrefKeySeenBasics = "FloatMarket_GuideSeen_Basics";
    private const string PrefKeySeenTide = "FloatMarket_GuideSeen_Tide";
    private const string PrefKeySeenAnchor = "FloatMarket_GuideSeen_Anchor";

    private static GameGuideController _instance;
    public static bool IsOpen => _instance != null && _instance._isOpen;

    [Header("Gameplay System References")]
    [SerializeField] private BoardBuilder3D board;
    [SerializeField] private GameplayRunner runner;
    [SerializeField] private GameplayHUDController hud;
    [SerializeField] private Canvas hudCanvas;

    [Header("Popup Frame & Buttons (Sliced UI Sprites)")]
    [SerializeField] private Sprite sprPopupBamboo;
    [SerializeField] private Sprite sprTabActive;   // btn_green
    [SerializeField] private Sprite sprTabIdle;     // btn_cream
    [SerializeField] private Sprite sprCardIconSlot;// btn_hud_slot

    [Header("Tab 1 Illustrations: Basics")]
    [SerializeField] private Sprite sprCardGoal;    // icon_star
    [SerializeField] private Sprite sprCardPlace;   // icon_mode_place
    [SerializeField] private Sprite sprCardErase;   // icon_mode_erase
    [SerializeField] private Sprite sprCardPlay;    // btn_go_compass
    [SerializeField] private Sprite sprCardHint;    // icon_hint

    [Header("Tab 2 Illustrations: Tides")]
    [SerializeField] private Sprite sprCardTide;    // icon_tide
    [SerializeField] private Sprite sprCardShoal;   // alert_shoal
    [SerializeField] private Sprite sprCardBridge;  // alert_bridge

    [Header("Tab 3 Illustrations: Anchor")]
    [SerializeField] private Sprite sprCardAnchor;  // icon_anchor
    [SerializeField] private Sprite sprCardCollide; // alert_collision

    private static readonly Color ColorTextDark = new Color(0.176f, 0.129f, 0.094f, 1f); // #2D2118
    private static readonly Color ColorTitleTeal = new Color(0.086f, 0.420f, 0.478f, 1f); // #166B7A
    private static readonly Color ColorCardBorder = new Color(0.76f, 0.62f, 0.39f, 1f);
    private static readonly Color ColorCardFill = new Color(1.00f, 0.975f, 0.905f, 1f);

    private static Sprite _cardBgSprite;

    private GameObject _panelRoot;
    private CanvasGroup _panelGroup;
    private RectTransform _boxRect;
    private TMP_Text _txtTitle;
    private TMP_Text _txtGotIt;
    private readonly Image[] _tabImages = new Image[3];
    private readonly TMP_Text[] _tabLabels = new TMP_Text[3];
    private ScrollRect _scrollRect;
    private RectTransform _contentRect;

    private bool _isOpen;
    private int _currentTab;
    private Coroutine _animRoutine;
    private Coroutine _autoOpenRoutine;

    /// <summary>Resets all seen guide flags when the player resets progress in Settings.</summary>
    public static void ResetSeenFlags()
    {
      PlayerPrefs.DeleteKey(PrefKeySeenBasics);
      PlayerPrefs.DeleteKey(PrefKeySeenTide);
      PlayerPrefs.DeleteKey(PrefKeySeenAnchor);
      PlayerPrefs.Save();
    }

    private void Awake()
    {
      _instance = this;
      BuildGuideUI();
    }

    private void OnDestroy()
    {
      if (_instance == this) _instance = null;
    }

    private void OnEnable()
    {
      if (hud != null) hud.OnGuideRequested += HandleManualGuideRequested;
      if (runner != null) runner.OnLevelLoaded += ScheduleAutoCheck;
      LocalizationUtils.OnLanguageChanged += RefreshCurrentView;
    }

    private int _lastScreenW;
    private int _lastScreenH;
    private float _fitScale = 1f;

    private void OnDisable()
    {
      _isOpen = false;
      AudioManager.SetMusicDucked(false);
      if (hud != null) hud.OnGuideRequested -= HandleManualGuideRequested;
      if (runner != null) runner.OnLevelLoaded -= ScheduleAutoCheck;
      LocalizationUtils.OnLanguageChanged -= RefreshCurrentView;
    }

    private void Start()
    {
      ScheduleAutoCheck();
    }

    private void Update()
    {
      if (_isOpen)
      {
        if (Screen.width != _lastScreenW || Screen.height != _lastScreenH)
        {
          FitBoxToCanvas();
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
          CloseGuide();
        }
      }
    }

    private void HandleManualGuideRequested()
    {
      if (CloudTransition.IsTransitioning) return;

      // Manual open: default to the tab matching the active level's mechanics (user can still switch tabs freely)
      int defaultTab = 0;
      if (board != null && board.CurrentLevel != null)
      {
        if (board.CurrentLevel.Budget != null && board.CurrentLevel.Budget.Anchor > 0) defaultTab = 2;
        else if (board.HasTideObstacles) defaultTab = 1;
      }
      OpenGuide(defaultTab);
    }

    private void ScheduleAutoCheck()
    {
      if (_autoOpenRoutine != null) StopCoroutine(_autoOpenRoutine);
      _autoOpenRoutine = StartCoroutine(AutoOpenRoutine());
    }

    private IEnumerator AutoOpenRoutine()
    {
      // Wait for BoardBuilder to finish generating the level and CloudTransition to clear
      while (board == null || board.CurrentLevel == null || CloudTransition.IsTransitioning)
      {
        yield return null;
      }

      yield return new WaitForSecondsRealtime(0.22f);

      if (CloudTransition.IsTransitioning || (runner != null && runner.IsRunning))
      {
        _autoOpenRoutine = null;
        yield break;
      }

      string id = board.CurrentLevel.Id;
      if (id == "w1-01" && PlayerPrefs.GetInt(PrefKeySeenBasics, 0) == 0)
      {
        PlayerPrefs.SetInt(PrefKeySeenBasics, 1);
        PlayerPrefs.Save();
        OpenGuide(0);
      }
      else if (id == "w1-06" && PlayerPrefs.GetInt(PrefKeySeenTide, 0) == 0)
      {
        PlayerPrefs.SetInt(PrefKeySeenTide, 1);
        PlayerPrefs.Save();
        OpenGuide(1);
      }
      else if (id == "w1-08" && PlayerPrefs.GetInt(PrefKeySeenAnchor, 0) == 0)
      {
        PlayerPrefs.SetInt(PrefKeySeenAnchor, 1);
        PlayerPrefs.Save();
        OpenGuide(2);
      }

      _autoOpenRoutine = null;
    }

    public void OpenGuide(int tabIndex)
    {
      if (_panelRoot == null) return;

      _isOpen = true;
      AudioManager.SetMusicDucked(true);
      _panelRoot.SetActive(true);
      _panelRoot.transform.SetAsLastSibling();
      FitBoxToCanvas();

      SelectTab(Mathf.Clamp(tabIndex, 0, 2), playSound: false);

      if (_animRoutine != null) StopCoroutine(_animRoutine);
      _animRoutine = StartCoroutine(AnimatePopupRoutine(opening: true));
    }

    private void FitBoxToCanvas()
    {
      _lastScreenW = Screen.width;
      _lastScreenH = Screen.height;
      if (_boxRect == null || _panelRoot == null) return;

      RectTransform parentRt = _panelRoot.GetComponent<RectTransform>();
      if (parentRt == null) return;

      float canvasW = parentRt.rect.width;
      float canvasH = parentRt.rect.height;
      if (canvasW <= 1f || canvasH <= 1f)
      {
        Canvas.ForceUpdateCanvases();
        canvasW = parentRt.rect.width;
        canvasH = parentRt.rect.height;
      }

      if (canvasW > 1f && canvasH > 1f)
      {
        _fitScale = Mathf.Clamp(Mathf.Min((canvasW - 40f) / 1000f, (canvasH - 120f) / 1180f), 0.55f, 1.08f);
        _boxRect.localScale = Vector3.one * _fitScale;
      }
    }

    public void CloseGuide()
    {
      if (!_isOpen || _panelRoot == null) return;

      _isOpen = false;
      AudioManager.SetMusicDucked(false);
      if (_animRoutine != null) StopCoroutine(_animRoutine);
      _animRoutine = StartCoroutine(AnimatePopupRoutine(opening: false));
    }

    private void SelectTab(int tabIndex, bool playSound)
    {
      _currentTab = Mathf.Clamp(tabIndex, 0, 2);
      if (playSound) AudioManager.PlayButtonClick();
      RefreshCurrentView();
    }

    private void RefreshCurrentView()
    {
      if (_panelRoot == null) return;

      LocalizationUtils.Apply(_txtTitle, LocKey.GuideTitle);
      LocalizationUtils.Apply(_txtGotIt, LocKey.GuideGotIt);
      LocalizationUtils.Apply(_tabLabels[0], LocKey.GuideTabBasics);
      LocalizationUtils.Apply(_tabLabels[1], LocKey.GuideTabTide);
      LocalizationUtils.Apply(_tabLabels[2], LocKey.GuideTabAnchor);

      for (int i = 0; i < 3; i++)
      {
        bool active = i == _currentTab;
        if (_tabImages[i] != null)
        {
          Sprite spr = active ? sprTabActive : sprTabIdle;
          if (spr != null) _tabImages[i].sprite = spr;
          _tabImages[i].color = active ? Color.white : new Color(0.95f, 0.92f, 0.86f, 0.95f);
        }
        if (_tabLabels[i] != null)
        {
          _tabLabels[i].color = active ? Color.white : ColorTextDark;
        }
      }

      RebuildCardsForTab(_currentTab);
    }

    private void RebuildCardsForTab(int tabIndex)
    {
      if (_contentRect == null) return;

      for (int i = _contentRect.childCount - 1; i >= 0; i--)
      {
        Destroy(_contentRect.GetChild(i).gameObject);
      }

      if (tabIndex == 0)
      {
        AddGuideCard(sprCardGoal, LocKey.GuideGoalTitle, LocKey.GuideGoalDesc);
        AddGuideCard(sprCardPlace, LocKey.GuidePlaceTitle, LocKey.GuidePlaceDesc);
        AddGuideCard(sprCardErase, LocKey.GuideEraseTitle, LocKey.GuideEraseDesc);
        AddGuideCard(sprCardPlay, LocKey.GuidePlayTitle, LocKey.GuidePlayDesc);
        AddGuideCard(sprCardHint, LocKey.GuideHintTitle, LocKey.GuideHintDesc);
      }
      else if (tabIndex == 1)
      {
        AddGuideCard(sprCardTide, LocKey.GuideTideCycleTitle, LocKey.GuideTideCycleDesc);
        AddGuideCard(sprCardShoal, LocKey.GuideShoalTitle, LocKey.GuideShoalDesc);
        AddGuideCard(sprCardBridge, LocKey.GuideBridgeTitle, LocKey.GuideBridgeDesc);
      }
      else
      {
        AddGuideCard(sprCardAnchor, LocKey.GuideAnchorTitle, LocKey.GuideAnchorDesc);
        AddGuideCard(sprCardCollide, LocKey.GuideAnchorTipTitle, LocKey.GuideAnchorTipDesc);
      }

      Canvas.ForceUpdateCanvases();
      LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRect);
      Canvas.ForceUpdateCanvases();
      LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRect);

      if (_scrollRect != null)
      {
        _scrollRect.verticalNormalizedPosition = 1f;
      }
    }

    private void AddGuideCard(Sprite iconSprite, string titleKey, string descKey)
    {
      if (_cardBgSprite == null) _cardBgSprite = CreateCardBgSprite(64);

      var cardGo = new GameObject("GuideCard");
      cardGo.transform.SetParent(_contentRect, false);

      var cardImg = cardGo.AddComponent<Image>();
      cardImg.sprite = _cardBgSprite;
      cardImg.type = Image.Type.Sliced;
      cardImg.color = Color.white;
      cardImg.raycastTarget = false;

      var hlg = cardGo.AddComponent<HorizontalLayoutGroup>();
      hlg.padding = new RectOffset(18, 22, 14, 14);
      hlg.spacing = 20f;
      hlg.childAlignment = TextAnchor.MiddleLeft;
      hlg.childControlWidth = true;
      hlg.childControlHeight = true;
      hlg.childForceExpandWidth = false;
      hlg.childForceExpandHeight = false;

      var cardLe = cardGo.AddComponent<LayoutElement>();
      cardLe.minHeight = 122f;

      // 1. Left illustration sprite frame
      var slotGo = new GameObject("IconSlot");
      slotGo.transform.SetParent(cardGo.transform, false);
      var slotImg = slotGo.AddComponent<Image>();
      if (sprCardIconSlot != null)
      {
        slotImg.sprite = sprCardIconSlot;
        slotImg.color = Color.white;
      }
      else
      {
        slotImg.color = new Color(0.95f, 0.90f, 0.78f, 1f);
      }
      slotImg.preserveAspect = true;
      slotImg.raycastTarget = false;

      var slotLe = slotGo.AddComponent<LayoutElement>();
      slotLe.minWidth = 96f;
      slotLe.preferredWidth = 96f;
      slotLe.minHeight = 96f;
      slotLe.preferredHeight = 96f;

      if (iconSprite != null)
      {
        var iconGo = new GameObject("Icon");
        iconGo.transform.SetParent(slotGo.transform, false);
        var iconImg = iconGo.AddComponent<Image>();
        iconImg.sprite = iconSprite;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        RectTransform irt = iconImg.rectTransform;
        irt.anchorMin = Vector2.zero;
        irt.anchorMax = Vector2.one;
        irt.offsetMin = Vector2.zero;
        irt.offsetMax = Vector2.zero;
        irt.anchoredPosition = new Vector2(0f, 4f);
        irt.localScale = Vector3.one * 0.66f;
      }

      // 2. Right Title + Description text column
      var txtColGo = new GameObject("TextColumn");
      txtColGo.transform.SetParent(cardGo.transform, false);
      var vlg = txtColGo.AddComponent<VerticalLayoutGroup>();
      vlg.spacing = 5f;
      vlg.childAlignment = TextAnchor.MiddleLeft;
      vlg.childControlWidth = true;
      vlg.childControlHeight = true;
      vlg.childForceExpandWidth = true;
      vlg.childForceExpandHeight = false;

      var colLe = txtColGo.AddComponent<LayoutElement>();
      colLe.flexibleWidth = 1f;

      var titleGo = new GameObject("Title");
      titleGo.transform.SetParent(txtColGo.transform, false);
      var tmpTitle = titleGo.AddComponent<TextMeshProUGUI>();
      tmpTitle.text = LocalizationUtils.Get(titleKey);
      tmpTitle.fontSize = 27f;
      tmpTitle.fontStyle = FontStyles.Bold;
      tmpTitle.color = ColorTitleTeal;
      tmpTitle.enableWordWrapping = true;
      tmpTitle.raycastTarget = false;

      var descGo = new GameObject("Description");
      descGo.transform.SetParent(txtColGo.transform, false);
      var tmpDesc = descGo.AddComponent<TextMeshProUGUI>();
      tmpDesc.text = LocalizationUtils.Get(descKey);
      tmpDesc.fontSize = 22f;
      tmpDesc.color = ColorTextDark;
      tmpDesc.enableWordWrapping = true;
      tmpDesc.raycastTarget = false;
    }

    // ==================== AUTO-BUILD POPUP FRAME UI ====================

    private void BuildGuideUI()
    {
      Transform parent = hudCanvas != null ? hudCanvas.transform : transform;

      // 1. Dimmed full-screen backdrop (tap outside dialog to close)
      _panelRoot = new GameObject("Panel_Guide");
      _panelRoot.transform.SetParent(parent, false);
      var rootRt = _panelRoot.AddComponent<RectTransform>();
      rootRt.anchorMin = Vector2.zero;
      rootRt.anchorMax = Vector2.one;
      rootRt.offsetMin = Vector2.zero;
      rootRt.offsetMax = Vector2.zero;

      _panelGroup = _panelRoot.AddComponent<CanvasGroup>();

      var dimImg = _panelRoot.AddComponent<Image>();
      dimImg.color = new Color(0.08f, 0.06f, 0.04f, 0.66f);
      dimImg.raycastTarget = true;

      var dimBtn = _panelRoot.AddComponent<Button>();
      dimBtn.transition = Selectable.Transition.None;
      dimBtn.onClick.AddListener(CloseGuide);

      // 2. Vertical bamboo panel framing the entire guide (1000 x 1180)
      var boxGo = new GameObject("Box_Guide");
      boxGo.transform.SetParent(_panelRoot.transform, false);
      _boxRect = boxGo.AddComponent<RectTransform>();
      _boxRect.anchorMin = new Vector2(0.5f, 0.5f);
      _boxRect.anchorMax = new Vector2(0.5f, 0.5f);
      _boxRect.pivot = new Vector2(0.5f, 0.5f);
      _boxRect.anchoredPosition = Vector2.zero;
      _boxRect.sizeDelta = new Vector2(1000f, 1180f);

      var boxImg = boxGo.AddComponent<Image>();
      if (sprPopupBamboo != null)
      {
        boxImg.sprite = sprPopupBamboo;
        boxImg.color = Color.white;
      }
      else
      {
        boxImg.color = new Color(0.96f, 0.91f, 0.80f, 1f);
      }
      boxImg.raycastTarget = true;

      // 3. Title centered neatly beneath the top bamboo beam (~152px inset)
      var titleGo = new GameObject("Txt_GuideTitle");
      titleGo.transform.SetParent(boxGo.transform, false);
      var titleRt = titleGo.AddComponent<RectTransform>();
      titleRt.anchorMin = new Vector2(0.5f, 1f);
      titleRt.anchorMax = new Vector2(0.5f, 1f);
      titleRt.pivot = new Vector2(0.5f, 1f);
      titleRt.anchoredPosition = new Vector2(0f, -152f);
      titleRt.sizeDelta = new Vector2(680f, 54f);

      _txtTitle = titleGo.AddComponent<TextMeshProUGUI>();
      _txtTitle.fontSize = 38f;
      _txtTitle.fontStyle = FontStyles.Bold;
      _txtTitle.alignment = TextAlignmentOptions.Center;
      _txtTitle.color = ColorTextDark;
      _txtTitle.raycastTarget = false;

      // 4. Row of 3 Tab buttons centered inside the parchment interior
      var tabRowGo = new GameObject("Row_Tabs");
      tabRowGo.transform.SetParent(boxGo.transform, false);
      var tabRowRt = tabRowGo.AddComponent<RectTransform>();
      tabRowRt.anchorMin = new Vector2(0.5f, 1f);
      tabRowRt.anchorMax = new Vector2(0.5f, 1f);
      tabRowRt.pivot = new Vector2(0.5f, 1f);
      tabRowRt.anchoredPosition = new Vector2(0f, -216f);
      tabRowRt.sizeDelta = new Vector2(688f, 64f);

      var tabHlg = tabRowGo.AddComponent<HorizontalLayoutGroup>();
      tabHlg.spacing = 12f;
      tabHlg.childControlWidth = true;
      tabHlg.childControlHeight = true;
      tabHlg.childForceExpandWidth = true;
      tabHlg.childForceExpandHeight = true;

      for (int i = 0; i < 3; i++)
      {
        int tabIdx = i;
        var tabGo = new GameObject($"Btn_Tab_{i}");
        tabGo.transform.SetParent(tabRowGo.transform, false);
        var tabImg = tabGo.AddComponent<Image>();
        tabImg.sprite = sprTabIdle;
        tabImg.color = Color.white;

        var tabBtn = tabGo.AddComponent<Button>();
        tabBtn.onClick.AddListener(() => SelectTab(tabIdx, playSound: true));
        tabGo.AddComponent<UIButtonPunch>();

        var lblGo = new GameObject("Label");
        lblGo.transform.SetParent(tabGo.transform, false);
        var lblRt = lblGo.AddComponent<RectTransform>();
        lblRt.anchorMin = Vector2.zero;
        lblRt.anchorMax = Vector2.one;
        lblRt.offsetMin = Vector2.zero;
        lblRt.offsetMax = Vector2.zero;

        var lbl = lblGo.AddComponent<TextMeshProUGUI>();
        lbl.fontSize = 23f;
        lbl.fontStyle = FontStyles.Bold;
        lbl.alignment = TextAlignmentOptions.Center;
        lbl.color = ColorTextDark;
        lbl.raycastTarget = false;

        _tabImages[i] = tabImg;
        _tabLabels[i] = lbl;
      }

      // 5. ScrollRect + RectMask2D region (150px left/right padding, 296px top, 255px bottom)
      var scrollGo = new GameObject("Scroll_Cards");
      scrollGo.transform.SetParent(boxGo.transform, false);
      var scrollRt = scrollGo.AddComponent<RectTransform>();
      scrollRt.anchorMin = Vector2.zero;
      scrollRt.anchorMax = Vector2.one;
      scrollRt.offsetMin = new Vector2(150f, 255f);
      scrollRt.offsetMax = new Vector2(-150f, -296f);

      var scrollBg = scrollGo.AddComponent<Image>();
      scrollBg.color = new Color(0f, 0f, 0f, 0f);
      scrollBg.raycastTarget = true;

      _scrollRect = scrollGo.AddComponent<ScrollRect>();
      _scrollRect.horizontal = false;
      _scrollRect.vertical = true;
      _scrollRect.movementType = ScrollRect.MovementType.Elastic;
      _scrollRect.scrollSensitivity = 35f;

      var viewportGo = new GameObject("Viewport");
      viewportGo.transform.SetParent(scrollGo.transform, false);
      var vpRt = viewportGo.AddComponent<RectTransform>();
      vpRt.anchorMin = Vector2.zero;
      vpRt.anchorMax = Vector2.one;
      vpRt.offsetMin = Vector2.zero;
      vpRt.offsetMax = Vector2.zero;
      viewportGo.AddComponent<RectMask2D>();
      _scrollRect.viewport = vpRt;

      var contentGo = new GameObject("Content");
      contentGo.transform.SetParent(viewportGo.transform, false);
      _contentRect = contentGo.AddComponent<RectTransform>();
      _contentRect.anchorMin = new Vector2(0f, 1f);
      _contentRect.anchorMax = new Vector2(1f, 1f);
      _contentRect.pivot = new Vector2(0.5f, 1f);
      _contentRect.anchoredPosition = Vector2.zero;
      _contentRect.sizeDelta = new Vector2(0f, 0f);

      var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
      vlg.padding = new RectOffset(8, 8, 8, 12);
      vlg.spacing = 14f;
      vlg.childControlWidth = true;
      vlg.childControlHeight = true;
      vlg.childForceExpandWidth = true;
      vlg.childForceExpandHeight = false;

      var csf = contentGo.AddComponent<ContentSizeFitter>();
      csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
      csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

      _scrollRect.content = _contentRect;

      // 6. "GOT IT!" button seated cleanly above the bottom bamboo bar (~198px from bottom)
      var okGo = new GameObject("Btn_GotIt");
      okGo.transform.SetParent(boxGo.transform, false);
      var okRt = okGo.AddComponent<RectTransform>();
      okRt.anchorMin = new Vector2(0.5f, 0f);
      okRt.anchorMax = new Vector2(0.5f, 0f);
      okRt.pivot = new Vector2(0.5f, 0.5f);
      okRt.anchoredPosition = new Vector2(0f, 198f);
      okRt.sizeDelta = new Vector2(280f, 70f);

      var okImg = okGo.AddComponent<Image>();
      okImg.sprite = sprTabActive != null ? sprTabActive : sprTabIdle;
      okImg.color = Color.white;

      var okBtn = okGo.AddComponent<Button>();
      okBtn.onClick.AddListener(CloseGuide);
      okGo.AddComponent<UIButtonPunch>();

      var okLblGo = new GameObject("Label");
      okLblGo.transform.SetParent(okGo.transform, false);
      var okLblRt = okLblGo.AddComponent<RectTransform>();
      okLblRt.anchorMin = Vector2.zero;
      okLblRt.anchorMax = Vector2.one;
      okLblRt.offsetMin = Vector2.zero;
      okLblRt.offsetMax = Vector2.zero;

      _txtGotIt = okLblGo.AddComponent<TextMeshProUGUI>();
      _txtGotIt.fontSize = 28f;
      _txtGotIt.fontStyle = FontStyles.Bold;
      _txtGotIt.alignment = TextAlignmentOptions.Center;
      _txtGotIt.color = Color.white;
      _txtGotIt.raycastTarget = false;

      _panelRoot.SetActive(false);
    }

    private IEnumerator AnimatePopupRoutine(bool opening)
    {
      if (_panelGroup != null) _panelGroup.interactable = false;

      float dur = opening ? 0.24f : 0.16f;
      float elapsed = 0f;

      while (elapsed < dur)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / dur);

        if (opening)
        {
          float alpha = 1f - Mathf.Pow(1f - t, 3f);
          float back = 1f + 2.0f * Mathf.Pow(t - 1f, 3f) + 1.0f * Mathf.Pow(t - 1f, 2f);
          if (_panelGroup != null) _panelGroup.alpha = alpha;
          if (_boxRect != null) _boxRect.localScale = Vector3.one * (_fitScale * Mathf.LerpUnclamped(0.84f, 1f, back));
        }
        else
        {
          if (_panelGroup != null) _panelGroup.alpha = 1f - t;
          if (_boxRect != null) _boxRect.localScale = Vector3.Lerp(Vector3.one * _fitScale, Vector3.one * (_fitScale * 0.88f), t);
        }
        yield return null;
      }

      if (opening)
      {
        if (_panelGroup != null)
        {
          _panelGroup.alpha = 1f;
          _panelGroup.interactable = true;
        }
        if (_boxRect != null) _boxRect.localScale = Vector3.one * _fitScale;
      }
      else
      {
        if (_panelRoot != null) _panelRoot.SetActive(false);
        if (_boxRect != null) _boxRect.localScale = Vector3.one * _fitScale;
      }

      _animRoutine = null;
    }

    private static Sprite CreateCardBgSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      var pixels = new Color32[size * size];
      const float halfBox = 0.92f;
      const float cornerR = 0.24f;

      for (int y = 0; y < size; y++)
      {
        float ny = (y / (float)(size - 1)) * 2f - 1f;
        for (int x = 0; x < size; x++)
        {
          float nx = (x / (float)(size - 1)) * 2f - 1f;
          float ax = Mathf.Abs(nx);
          float ay = Mathf.Abs(ny);
          float qx = Mathf.Max(ax - (halfBox - cornerR), 0f);
          float qy = Mathf.Max(ay - (halfBox - cornerR), 0f);
          float outside = Mathf.Sqrt(qx * qx + qy * qy);
          float inside = Mathf.Min(Mathf.Max(ax - (halfBox - cornerR), ay - (halfBox - cornerR)), 0f);
          float sd = outside + inside - cornerR;

          float outerAlpha = Mathf.Clamp01(-sd / 0.05f);
          if (outerAlpha <= 0.001f)
          {
            pixels[y * size + x] = new Color32(0, 0, 0, 0);
            continue;
          }

          float borderT = Mathf.Clamp01((sd + 0.09f) / 0.05f);
          Color c = Color.Lerp(ColorCardFill, ColorCardBorder, borderT);
          c.a = outerAlpha;
          pixels[y * size + x] = c;
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      // 16px border per side so Image.Type.Sliced scales smoothly to any card length
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(16, 16, 16, 16));
    }
  }
}