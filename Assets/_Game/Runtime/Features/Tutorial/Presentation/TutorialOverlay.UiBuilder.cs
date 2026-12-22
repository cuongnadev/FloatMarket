using System;
using System.Collections.Generic;
using GheGame.Core;
using GheGame.Contracts.Localization;
using GheGame.Contracts.Tutorial;
using GheGame.Game.Localization;
using GheGame.Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GheGame.Game.Tutorial
{
  public sealed partial class TutorialOverlay : MonoBehaviour
  {
    private void BuildUI()
    {
      Transform parent = _hudCanvas != null ? _hudCanvas.transform : transform;

      // Root holds zero Image / zero ICanvasRaycastFilter so sibling controls never inherit DimBackdrop's filter
      _rootGo = new GameObject("Panel_TutorialOverlay", typeof(RectTransform));
      _rootGo.layer = 5;
      _rootGo.transform.SetParent(parent, false);
      _rootRt = _rootGo.GetComponent<RectTransform>();
      _rootRt.anchorMin = Vector2.zero;
      _rootRt.anchorMax = Vector2.one;
      _rootRt.offsetMin = Vector2.zero;
      _rootRt.offsetMax = Vector2.zero;

      var nestedCanvas = _rootGo.AddComponent<Canvas>();
      nestedCanvas.overrideSorting = true;
      nestedCanvas.sortingOrder = (_hudCanvas != null ? _hudCanvas.sortingOrder : 0) + 40;
      _rootGo.AddComponent<GraphicRaycaster>();

      BuildDimBackdropSibling();
      BuildDockedCardSibling();
      BuildDemoLayerSibling();
      BuildSkipConfirmModalSibling();
    }

    private void BuildDimBackdropSibling()
    {
      var dimGo = new GameObject("DimBackdrop", typeof(RectTransform));
      dimGo.layer = 5;
      dimGo.transform.SetParent(_rootRt, false);

      var dimRt = dimGo.GetComponent<RectTransform>();
      dimRt.anchorMin = Vector2.zero;
      dimRt.anchorMax = Vector2.one;
      dimRt.offsetMin = Vector2.zero;
      dimRt.offsetMax = Vector2.zero;

      _dimImg = dimGo.AddComponent<Image>();
      _dimImg.color = Color.white;
      _dimImg.raycastTarget = true;

      Shader shader = _spotlightShader != null ? _spotlightShader : GheGame.Core.Unity.ShaderRegistry.Find("FloatMarket/TutorialSpotlight");
      if (shader != null)
      {
        _spotlightMat = new Material(shader);
        Color c = DimRgb;
        c.a = DimAlphaIdle;
        _spotlightMat.SetColor(PropColor, c);
        _dimImg.material = _spotlightMat;
      }
      else
      {
        Color c = DimRgb;
        c.a = DimAlphaIdle;
        _dimImg.color = c;
      }

      var filter = dimGo.AddComponent<SpotlightBackdropRaycaster>();
      filter.Owner = this;
    }

    private void BuildDockedCardSibling()
    {
      var cardGo = new GameObject("Box_TutorialCard", typeof(RectTransform));
      cardGo.layer = 5;
      cardGo.transform.SetParent(_rootRt, false);

      _cardRt = cardGo.GetComponent<RectTransform>();
      _cardRt.anchorMin = new Vector2(0.5f, 0.5f);
      _cardRt.anchorMax = new Vector2(0.5f, 0.5f);
      _cardRt.pivot = new Vector2(0.5f, 0.5f);
      _cardRt.sizeDelta = new Vector2(740f, 160f);

      var cardImg = cardGo.AddComponent<Image>();
      cardImg.sprite = ProceduralUiSprites.RoundedCard;
      cardImg.type = Image.Type.Sliced;
      cardImg.color = ColorCreamCard;
      cardImg.raycastTarget = true;

      var outline = cardGo.AddComponent<Outline>();
      outline.effectColor = ColorGoldBorder;
      outline.effectDistance = new Vector2(4f, -4f);

      var shadow = cardGo.AddComponent<Shadow>();
      shadow.effectColor = new Color(0.10f, 0.07f, 0.04f, 0.40f);
      shadow.effectDistance = new Vector2(0f, -8f);

      var vlg = cardGo.AddComponent<VerticalLayoutGroup>();
      vlg.padding = new RectOffset(24, 24, 16, 18);
      vlg.spacing = 12f;
      vlg.childAlignment = TextAnchor.MiddleCenter;
      vlg.childControlWidth = true;
      vlg.childControlHeight = true;
      vlg.childForceExpandWidth = true;
      vlg.childForceExpandHeight = false;

      var csf = cardGo.AddComponent<ContentSizeFitter>();
      csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
      csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

      BuildCardHeaderRow(cardGo.transform);

      var txtGo = new GameObject("Txt_Tooltip", typeof(RectTransform));
      txtGo.layer = 5;
      txtGo.transform.SetParent(cardGo.transform, false);
      _txtTooltip = txtGo.AddComponent<TextMeshProUGUI>();
      if (_gameFont != null) _txtTooltip.font = _gameFont;
      _txtTooltip.fontSize = 31f;
      _txtTooltip.enableAutoSizing = true;
      _txtTooltip.fontSizeMin = 22f;
      _txtTooltip.fontSizeMax = 31f;
      _txtTooltip.fontStyle = FontStyles.Bold;
      _txtTooltip.alignment = TextAlignmentOptions.Center;
      _txtTooltip.color = ColorDarkWood;
      _txtTooltip.enableWordWrapping = true;
      _txtTooltip.raycastTarget = false;

      _footerRowGo = new GameObject("Row_FooterNext", typeof(RectTransform));
      _footerRowGo.layer = 5;
      _footerRowGo.transform.SetParent(cardGo.transform, false);
      var fHlg = _footerRowGo.AddComponent<HorizontalLayoutGroup>();
      fHlg.childAlignment = TextAnchor.MiddleCenter;
      fHlg.childControlWidth = false;
      fHlg.childControlHeight = false;

      _btnNext = BuildPillButton(
        "Btn_Next",
        _footerRowGo.transform,
        new Vector2(210f, 88f),
        ColorGreenBtn,
        Color.white,
        29f,
        out _txtNext);
      var nextOutline = _btnNext.gameObject.AddComponent<Outline>();
      nextOutline.effectColor = ColorDarkWood;
      nextOutline.effectDistance = new Vector2(3f, -3f);
      _nextBtnGroup = _btnNext.gameObject.AddComponent<CanvasGroup>();
      _btnNext.onClick.AddListener(() => OnNextClicked?.Invoke());
      _footerRowGo.SetActive(false);
    }

    private void BuildCardHeaderRow(Transform parentCard)
    {
      var headerGo = new GameObject("Row_Header", typeof(RectTransform));
      headerGo.layer = 5;
      headerGo.transform.SetParent(parentCard, false);

      var hlg = headerGo.AddComponent<HorizontalLayoutGroup>();
      hlg.spacing = 14f;
      hlg.childAlignment = TextAnchor.MiddleLeft;
      hlg.childControlWidth = true;
      hlg.childControlHeight = false;
      hlg.childForceExpandWidth = false;
      hlg.childForceExpandHeight = false;

      var badgeGo = new GameObject("Pill_StepBadge", typeof(RectTransform));
      badgeGo.layer = 5;
      badgeGo.transform.SetParent(headerGo.transform, false);
      var badgeLe = badgeGo.AddComponent<LayoutElement>();
      badgeLe.preferredWidth = 148f;
      badgeLe.preferredHeight = 46f;
      badgeGo.GetComponent<RectTransform>().sizeDelta = new Vector2(148f, 46f);

      var badgeImg = badgeGo.AddComponent<Image>();
      badgeImg.sprite = ProceduralUiSprites.RoundedPill;
      badgeImg.type = Image.Type.Sliced;
      badgeImg.color = ColorBadgeBg;
      badgeImg.raycastTarget = false;

      var badgeTxtGo = new GameObject("Label", typeof(RectTransform));
      badgeTxtGo.layer = 5;
      badgeTxtGo.transform.SetParent(badgeGo.transform, false);
      var badgeTxtRt = badgeTxtGo.GetComponent<RectTransform>();
      badgeTxtRt.anchorMin = Vector2.zero;
      badgeTxtRt.anchorMax = Vector2.one;
      badgeTxtRt.offsetMin = new Vector2(8f, 2f);
      badgeTxtRt.offsetMax = new Vector2(-8f, -2f);
      _txtStepBadge = badgeTxtGo.AddComponent<TextMeshProUGUI>();
      if (_gameFont != null) _txtStepBadge.font = _gameFont;
      _txtStepBadge.fontSize = 22f;
      _txtStepBadge.fontStyle = FontStyles.Bold;
      _txtStepBadge.alignment = TextAlignmentOptions.Center;
      _txtStepBadge.color = ColorBadgeInk;
      _txtStepBadge.raycastTarget = false;

      _progressTrackGo = new GameObject("Bar_ProgressTrack", typeof(RectTransform));
      _progressTrackGo.layer = 5;
      _progressTrackGo.transform.SetParent(headerGo.transform, false);
      var trackLe = _progressTrackGo.AddComponent<LayoutElement>();
      trackLe.flexibleWidth = 1f;
      trackLe.minWidth = 80f;
      trackLe.preferredHeight = 14f;
      _progressTrackGo.GetComponent<RectTransform>().sizeDelta = new Vector2(160f, 14f);

      var trackImg = _progressTrackGo.AddComponent<Image>();
      trackImg.sprite = ProceduralUiSprites.RoundedPill;
      trackImg.type = Image.Type.Sliced;
      trackImg.color = ColorTrackBg;
      trackImg.raycastTarget = false;

      var fillGo = new GameObject("Bar_ProgressFill", typeof(RectTransform));
      fillGo.layer = 5;
      fillGo.transform.SetParent(_progressTrackGo.transform, false);
      _progressFillRt = fillGo.GetComponent<RectTransform>();
      _progressFillRt.anchorMin = Vector2.zero;
      _progressFillRt.anchorMax = new Vector2(0.25f, 1f);
      _progressFillRt.offsetMin = Vector2.zero;
      _progressFillRt.offsetMax = Vector2.zero;

      var fillImg = fillGo.AddComponent<Image>();
      fillImg.sprite = ProceduralUiSprites.RoundedPill;
      fillImg.type = Image.Type.Sliced;
      fillImg.color = ColorProgressFill;
      fillImg.raycastTarget = false;

      _btnSkip = BuildPillButton(
        "Btn_SkipTutorial",
        headerGo.transform,
        new Vector2(142f, 52f),
        ColorSkipPillBg,
        ColorMutedWood,
        22f,
        out _txtSkip);
      _btnSkip.onClick.AddListener(OpenSkipConfirmModal);
    }

    private void BuildDemoLayerSibling()
    {
      var demoGo = new GameObject("Layer_DemoHand", typeof(RectTransform));
      demoGo.layer = 5;
      demoGo.transform.SetParent(_rootRt, false);

      _demoLayerRt = demoGo.GetComponent<RectTransform>();
      _demoLayerRt.anchorMin = Vector2.zero;
      _demoLayerRt.anchorMax = Vector2.one;
      _demoLayerRt.offsetMin = Vector2.zero;
      _demoLayerRt.offsetMax = Vector2.zero;
    }

    private void BuildSkipConfirmModalSibling()
    {
      _skipConfirmGo = new GameObject("Panel_SkipConfirm", typeof(RectTransform));
      _skipConfirmGo.layer = 5;
      _skipConfirmGo.transform.SetParent(_rootRt, false);

      var modalRt = _skipConfirmGo.GetComponent<RectTransform>();
      modalRt.anchorMin = Vector2.zero;
      modalRt.anchorMax = Vector2.one;
      modalRt.offsetMin = Vector2.zero;
      modalRt.offsetMax = Vector2.zero;

      var backdropImg = _skipConfirmGo.AddComponent<Image>();
      backdropImg.color = new Color(0.03f, 0.02f, 0.01f, 0.65f);
      backdropImg.raycastTarget = true;

      var boxGo = new GameObject("Box_SkipConfirm", typeof(RectTransform));
      boxGo.layer = 5;
      boxGo.transform.SetParent(modalRt, false);
      var boxRt = boxGo.GetComponent<RectTransform>();
      boxRt.anchorMin = new Vector2(0.5f, 0.5f);
      boxRt.anchorMax = new Vector2(0.5f, 0.5f);
      boxRt.pivot = new Vector2(0.5f, 0.5f);
      boxRt.sizeDelta = new Vector2(680f, 300f);

      var boxImg = boxGo.AddComponent<Image>();
      boxImg.sprite = ProceduralUiSprites.RoundedCard;
      boxImg.type = Image.Type.Sliced;
      boxImg.color = ColorCreamCard;
      boxImg.raycastTarget = true;

      var outline = boxGo.AddComponent<Outline>();
      outline.effectColor = ColorDarkWood;
      outline.effectDistance = new Vector2(4f, -4f);

      var vlg = boxGo.AddComponent<VerticalLayoutGroup>();
      vlg.padding = new RectOffset(36, 36, 32, 32);
      vlg.spacing = 28f;
      vlg.childAlignment = TextAnchor.MiddleCenter;
      vlg.childControlWidth = true;
      vlg.childControlHeight = true;
      vlg.childForceExpandWidth = true;
      vlg.childForceExpandHeight = false;

      var titleGo = new GameObject("Txt_ConfirmTitle", typeof(RectTransform));
      titleGo.layer = 5;
      titleGo.transform.SetParent(boxGo.transform, false);
      _txtConfirmTitle = titleGo.AddComponent<TextMeshProUGUI>();
      if (_gameFont != null) _txtConfirmTitle.font = _gameFont;
      _txtConfirmTitle.fontSize = 36f;
      _txtConfirmTitle.fontStyle = FontStyles.Bold;
      _txtConfirmTitle.alignment = TextAlignmentOptions.Center;
      _txtConfirmTitle.color = ColorDarkWood;
      _txtConfirmTitle.raycastTarget = false;

      var btnRow = new GameObject("Row_ConfirmButtons", typeof(RectTransform));
      btnRow.layer = 5;
      btnRow.transform.SetParent(boxGo.transform, false);

      var hlg = btnRow.AddComponent<HorizontalLayoutGroup>();
      hlg.spacing = 24f;
      hlg.childAlignment = TextAnchor.MiddleCenter;
      hlg.childControlWidth = false;
      hlg.childControlHeight = false;

      _btnConfirmYes = BuildPillButton(
        "Btn_ConfirmSkip",
        btnRow.transform,
        new Vector2(240f, 92f),
        ColorDangerBtn,
        Color.white,
        28f,
        out _txtConfirmYes);
      _btnConfirmYes.onClick.AddListener(() =>
      {
        CloseSkipConfirmModal();
        OnSkipConfirmed?.Invoke();
      });

      _btnConfirmNo = BuildPillButton(
        "Btn_ConfirmContinue",
        btnRow.transform,
        new Vector2(240f, 92f),
        ColorGreenBtn,
        Color.white,
        28f,
        out _txtConfirmNo);
      _btnConfirmNo.onClick.AddListener(CloseSkipConfirmModal);

      _skipConfirmGo.SetActive(false);
    }

    private Button BuildPillButton(
      string name,
      Transform parent,
      Vector2 size,
      Color bgColor,
      Color textColor,
      float fontSize,
      out TMP_Text label)
    {
      var go = new GameObject(name, typeof(RectTransform));
      go.layer = 5;
      go.transform.SetParent(parent, false);

      var rt = go.GetComponent<RectTransform>();
      rt.sizeDelta = size;

      var le = go.AddComponent<LayoutElement>();
      le.preferredWidth = size.x;
      le.preferredHeight = size.y;

      var img = go.AddComponent<Image>();
      img.sprite = ProceduralUiSprites.RoundedPill;
      img.type = Image.Type.Sliced;
      img.color = bgColor;
      img.raycastTarget = true;

      var btn = go.AddComponent<Button>();
      btn.transition = Selectable.Transition.None;
      go.AddComponent<UIButtonPunch>();

      var lblGo = new GameObject("Label", typeof(RectTransform));
      lblGo.layer = 5;
      lblGo.transform.SetParent(go.transform, false);
      var lblRt = lblGo.GetComponent<RectTransform>();
      lblRt.anchorMin = Vector2.zero;
      lblRt.anchorMax = Vector2.one;
      lblRt.offsetMin = new Vector2(10f, 4f);
      lblRt.offsetMax = new Vector2(-10f, -4f);

      label = lblGo.AddComponent<TextMeshProUGUI>();
      if (_gameFont != null) label.font = _gameFont;
      label.fontSize = fontSize;
      label.fontStyle = FontStyles.Bold;
      label.alignment = TextAlignmentOptions.Center;
      label.color = textColor;
      label.raycastTarget = false;

      return btn;
    }

    private TMP_FontAsset FindExistingGameFont()
    {
      if (_hudCanvas == null) return null;
      TMP_Text sample = _hudCanvas.GetComponentInChildren<TMP_Text>(true);
      return sample != null ? sample.font : null;
    }

  }
}
