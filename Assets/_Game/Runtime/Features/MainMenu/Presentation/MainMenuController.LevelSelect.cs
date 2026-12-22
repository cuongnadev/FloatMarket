using System.Collections;
using System.Collections.Generic;
using GheGame.Contracts.Audio;
using GheGame.Contracts.Economy;
using GheGame.Contracts.Gameplay;
using GheGame.Contracts.Localization;
using GheGame.Contracts.Navigation;
using GheGame.Contracts.UI;
using GheGame.Core.Unity;
using GheGame.Game.Economy;
using GheGame.Game.Localization;
using GheGame.Game.MainMenu;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  public partial class MainMenuController : MonoBehaviour
  {
    private void BuildLevelButtonsAutomatically()
    {
      if (_levelButtonsBuilt || levelButtonTemplate == null || levelsContainer == null || Progression == null) return;
      _levelButtonsBuilt = true;

      levelButtonTemplate.gameObject.SetActive(false);

      string[] ids = Progression.LevelIds;
      bool hasMultipleChapters = false;
      for (int i = 0; i < ids.Length; i++)
      {
        if (ParseWorldFromId(ids[i]) > 1) { hasMultipleChapters = true; break; }
      }

      if (levelsContainer is RectTransform gridRt)
      {
        gridRt.anchoredPosition = hasMultipleChapters ? new Vector2(0f, -78f) : new Vector2(0f, -45f);
        gridRt.sizeDelta = hasMultipleChapters ? new Vector2(860f, 1080f) : new Vector2(860f, 1180f);
      }

      GridLayoutGroup grid = levelsContainer.GetComponent<GridLayoutGroup>();
      if (grid != null)
      {
        grid.cellSize = hasMultipleChapters ? new Vector2(226f, 146f) : new Vector2(226f, 152f);
        grid.spacing = hasMultipleChapters ? new Vector2(36f, 20f) : new Vector2(36f, 24f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        grid.childAlignment = TextAnchor.MiddleCenter;
      }

      if (hasMultipleChapters && levelsContainer.parent != null)
      {
        BuildChapterTabBar(levelsContainer.parent);
      }

      for (int i = 0; i < ids.Length; i++)
      {
        int index = i;
        Button btn = Instantiate(levelButtonTemplate, levelsContainer);
        btn.name = "Btn_Level_" + ids[i];
        btn.gameObject.SetActive(true);
        EnsurePunch(btn);

        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(() => OnSelectLevelClicked(index));

        var slot = new LevelButtonSlot
        {
          Button = btn,
          Label = btn.GetComponentInChildren<TMP_Text>(),
          StarIcon = CreateCornerStar(btn.transform),
          LockIcon = CreateCenterLock(btn.transform),
          World = ParseWorldFromId(ids[i])
        };
        _spawnedSlots.Add(slot);
      }

      ApplyChapterFilter();
    }

    private void BuildChapterTabBar(Transform parent)
    {
      var barGo = new GameObject("ChapterTabBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
      barGo.transform.SetParent(parent, false);
      var barRt = barGo.GetComponent<RectTransform>();
      barRt.anchorMin = new Vector2(0.5f, 0.5f);
      barRt.anchorMax = new Vector2(0.5f, 0.5f);
      barRt.pivot = new Vector2(0.5f, 0.5f);
      barRt.anchoredPosition = new Vector2(0f, 512f);
      barRt.sizeDelta = new Vector2(780f, 84f);

      var hlg = barGo.GetComponent<HorizontalLayoutGroup>();
      hlg.spacing = 24f;
      hlg.childAlignment = TextAnchor.MiddleCenter;
      hlg.childControlWidth = true;
      hlg.childControlHeight = true;
      hlg.childForceExpandWidth = true;
      hlg.childForceExpandHeight = true;

      CreateChapterTabButton(barGo.transform, "Btn_Chapter_1", 1, out _imgTabCh1, out _txtTabCh1);
      CreateChapterTabButton(barGo.transform, "Btn_Chapter_2", 2, out _imgTabCh2, out _txtTabCh2);
      UpdateChapterTabVisuals();
    }

    private void CreateChapterTabButton(Transform parent, string name, int chapter, out Image bgImg, out TMP_Text label)
    {
      var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
      go.transform.SetParent(parent, false);

      bgImg = go.GetComponent<Image>();
      Image templateImg = levelButtonTemplate != null ? levelButtonTemplate.image : null;
      if (templateImg != null && templateImg.sprite != null)
      {
        bgImg.sprite = templateImg.sprite;
        bgImg.type = templateImg.type;
        bgImg.pixelsPerUnitMultiplier = templateImg.pixelsPerUnitMultiplier;
      }
      else
      {
        bgImg.sprite = ProceduralUiSprites.RoundedPill;
        bgImg.type = Image.Type.Sliced;
      }
      bgImg.raycastTarget = true;

      Button btn = go.GetComponent<Button>();
      btn.targetGraphic = bgImg;
      EnsurePunch(btn);
      int targetChapter = chapter;
      btn.onClick.AddListener(() => SelectChapter(targetChapter));

      var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
      txtGo.transform.SetParent(go.transform, false);
      var txtRt = txtGo.GetComponent<RectTransform>();
      txtRt.anchorMin = Vector2.zero;
      txtRt.anchorMax = Vector2.one;
      txtRt.offsetMin = new Vector2(14f, 4f);
      txtRt.offsetMax = new Vector2(-14f, -4f);

      label = txtGo.GetComponent<TextMeshProUGUI>();
      if (txtLevelsTitle != null && txtLevelsTitle.font != null)
      {
        label.font = txtLevelsTitle.font;
      }
      label.fontSize = 30f;
      label.fontStyle = FontStyles.Bold;
      label.alignment = TextAlignmentOptions.Center;
      label.enableAutoSizing = true;
      label.fontSizeMin = 20f;
      label.fontSizeMax = 30f;
      label.raycastTarget = false;
    }

    private void SelectChapter(int chapter)
    {
      if (_activeChapter == chapter) return;
      _audioService?.PlayButtonClick();
      _activeChapter = chapter;
      ApplyChapterFilter();
      RefreshLevelButtons();
    }

    private void ApplyChapterFilter()
    {
      for (int i = 0; i < _spawnedSlots.Count; i++)
      {
        LevelButtonSlot slot = _spawnedSlots[i];
        slot.Button.gameObject.SetActive(slot.World == _activeChapter);
      }
      UpdateChapterTabVisuals();
    }

    private void UpdateChapterTabVisuals()
    {
      Color activeBg = new Color(1.00f, 0.94f, 0.72f, 1.00f);
      Color inactiveBg = new Color(0.76f, 0.73f, 0.68f, 0.88f);
      Color activeText = new Color(0.176f, 0.129f, 0.094f, 1f);  // #2D2118
      Color inactiveText = new Color(0.322f, 0.255f, 0.204f, 1f); // #524134

      if (_imgTabCh1 != null)
      {
        _imgTabCh1.color = _activeChapter == 1 ? activeBg : inactiveBg;
        _imgTabCh1.transform.localScale = Vector3.one * (_activeChapter == 1 ? 1.03f : 0.96f);
      }
      if (_txtTabCh1 != null) _txtTabCh1.color = _activeChapter == 1 ? activeText : inactiveText;
      if (_imgTabCh2 != null)
      {
        _imgTabCh2.color = _activeChapter == 2 ? activeBg : inactiveBg;
        _imgTabCh2.transform.localScale = Vector3.one * (_activeChapter == 2 ? 1.03f : 0.96f);
      }
      if (_txtTabCh2 != null) _txtTabCh2.color = _activeChapter == 2 ? activeText : inactiveText;
    }

    private static int ParseWorldFromId(string levelId)
    {
      if (string.IsNullOrEmpty(levelId)) return 1;
      string clean = levelId.TrimStart('w', 'W');
      int dash = clean.IndexOf('-');
      if (dash > 0 && int.TryParse(clean.Substring(0, dash), out int world) && world > 0)
      {
        return world;
      }
      return 1;
    }

    private Image CreateCornerStar(Transform parent)
    {
      if (sprStarIcon == null) return null;
      var go = new GameObject("Icon_Star");
      go.transform.SetParent(parent, false);
      var img = go.AddComponent<Image>();
      img.sprite = sprStarIcon;
      img.preserveAspect = true;
      img.raycastTarget = false;

      RectTransform rt = img.rectTransform;
      rt.anchorMin = new Vector2(1f, 1f);
      rt.anchorMax = new Vector2(1f, 1f);
      rt.pivot = new Vector2(0.5f, 0.5f);
      rt.anchoredPosition = new Vector2(-10f, -10f);
      rt.sizeDelta = new Vector2(44f, 44f);
      rt.localRotation = Quaternion.Euler(0f, 0f, -10f);
      go.SetActive(false);
      return img;
    }

    private Image CreateCenterLock(Transform parent)
    {
      if (sprLockIcon == null) return null;
      var go = new GameObject("Icon_Lock");
      go.transform.SetParent(parent, false);
      var img = go.AddComponent<Image>();
      img.sprite = sprLockIcon;
      img.preserveAspect = true;
      img.raycastTarget = false;

      RectTransform rt = img.rectTransform;
      rt.anchorMin = new Vector2(0.5f, 0.5f);
      rt.anchorMax = new Vector2(0.5f, 0.5f);
      rt.pivot = new Vector2(0.5f, 0.5f);
      rt.anchoredPosition = Vector2.zero;
      rt.sizeDelta = new Vector2(48f, 48f);
      go.SetActive(false);
      return img;
    }

    private void OnSelectLevelClicked(int index)
    {
      if (_sceneNavigator != null && _sceneNavigator.IsTransitioning) return;
      Progression?.SelectLevel(index);
      if (_sceneNavigator != null) _sceneNavigator.TransitionToScene(gameplaySceneName);
      else _sceneNavigator?.TransitionToScene(gameplaySceneName);
    }

    // ==================== LEVEL SELECT POPUP ====================

    private void OpenLevelSelect()
    {
      if (panelLevelSelect == null || (_sceneNavigator != null && _sceneNavigator.IsTransitioning)) return;
      if (Progression == null) return;
      string[] ids = Progression.LevelIds;
      if (ids.Length > 0)
      {
        int latestIdx = Mathf.Clamp(Progression.UnlockedCount - 1, 0, ids.Length - 1);
        _activeChapter = ParseWorldFromId(ids[latestIdx]);
      }
      ApplyChapterFilter();
      RefreshLevelButtons();

      if (_popupRoutine != null) StopCoroutine(_popupRoutine);
      _popupRoutine = StartCoroutine(OpenPopupRoutine());
    }

    private void CloseLevelSelect()
    {
      if (panelLevelSelect == null || !panelLevelSelect.activeSelf) return;

      if (_popupRoutine != null) StopCoroutine(_popupRoutine);
      _popupRoutine = StartCoroutine(ClosePopupRoutine());
    }

    private IEnumerator OpenPopupRoutine()
    {
      panelLevelSelect.SetActive(true);

      if (panelLevelSelectGroup != null)
      {
        panelLevelSelectGroup.alpha = 0f;
        panelLevelSelectGroup.interactable = false;
      }

      RectTransform panelRt = panelLevelSelect.GetComponent<RectTransform>();
      if (panelRt != null) panelRt.localScale = Vector3.one * 0.94f;

      for (int i = 0; i < _spawnedSlots.Count; i++)
      {
        Button btn = _spawnedSlots[i].Button;
        if (!btn.gameObject.activeSelf) continue;
        if (btn.TryGetComponent(out UIButtonPunch punch)) punch.enabled = false;
        btn.transform.localScale = Vector3.zero;
      }

      float duration = 0.22f;
      float elapsed = 0f;
      while (elapsed < duration)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float ease = 1f - Mathf.Pow(1f - t, 3f);

        if (panelLevelSelectGroup != null) panelLevelSelectGroup.alpha = ease;
        if (panelRt != null) panelRt.localScale = Vector3.Lerp(Vector3.one * 0.94f, Vector3.one, ease);
        yield return null;
      }

      if (panelLevelSelectGroup != null)
      {
        panelLevelSelectGroup.alpha = 1f;
        panelLevelSelectGroup.interactable = true;
      }
      if (panelRt != null) panelRt.localScale = Vector3.one;

      int visibleIdx = 0;
      for (int i = 0; i < _spawnedSlots.Count; i++)
      {
        if (!_spawnedSlots[i].Button.gameObject.activeSelf) continue;
        StartCoroutine(PopSingleButtonRoutine(_spawnedSlots[i].Button.transform, delay: visibleIdx * 0.04f));
        visibleIdx++;
      }

      _popupRoutine = null;
    }

    private IEnumerator PopSingleButtonRoutine(Transform target, float delay)
    {
      if (delay > 0f)
      {
        float wait = 0f;
        while (wait < delay)
        {
          wait += Time.unscaledDeltaTime;
          yield return null;
        }
      }

      float duration = 0.22f;
      float elapsed = 0f;
      while (elapsed < duration)
      {
        if (target == null) yield break;
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float s = 1f + 2.4f * Mathf.Pow(t - 1f, 3f) + 1.4f * Mathf.Pow(t - 1f, 2f);
        target.localScale = Vector3.one * Mathf.Max(0f, s);
        yield return null;
      }

      if (target != null)
      {
        target.localScale = Vector3.one;
        if (target.TryGetComponent(out UIButtonPunch punch)) punch.enabled = true;
      }
    }

    private IEnumerator ClosePopupRoutine()
    {
      if (panelLevelSelectGroup != null) panelLevelSelectGroup.interactable = false;
      RectTransform panelRt = panelLevelSelect.GetComponent<RectTransform>();

      float duration = 0.16f;
      float elapsed = 0f;
      while (elapsed < duration)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        if (panelLevelSelectGroup != null) panelLevelSelectGroup.alpha = 1f - t;
        if (panelRt != null) panelRt.localScale = Vector3.Lerp(Vector3.one, Vector3.one * 0.94f, t);
        yield return null;
      }

      panelLevelSelect.SetActive(false);
      if (panelRt != null) panelRt.localScale = Vector3.one;
      _popupRoutine = null;
    }

    // ==================== SETTINGS POPUP ====================

    private void RefreshLevelButtons()
    {
      if (Progression == null) return;
      int unlocked = Progression.UnlockedCount;
      string[] ids = Progression.LevelIds;

      for (int i = 0; i < _spawnedSlots.Count; i++)
      {
        LevelButtonSlot slot = _spawnedSlots[i];
        bool isUnlocked = i < unlocked;
        bool isCleared = Progression.IsLevelCleared(ids[i]) || (i < unlocked - 1);

        slot.Button.interactable = isUnlocked;

        if (slot.Button.image != null)
        {
          slot.Button.image.color = isUnlocked ? Color.white : new Color(0.75f, 0.75f, 0.75f, 0.55f);
        }

        if (slot.StarIcon != null)
        {
          slot.StarIcon.gameObject.SetActive(isCleared);
        }

        if (slot.LockIcon != null)
        {
          slot.LockIcon.gameObject.SetActive(!isUnlocked);
        }

        if (slot.Label != null)
        {
          if (isUnlocked)
          {
            slot.Label.gameObject.SetActive(true);
            slot.Label.text = Progression.FormatLabel(ids[i]);
          }
          else if (slot.LockIcon != null)
          {
            slot.Label.gameObject.SetActive(false);
          }
          else
          {
            slot.Label.gameObject.SetActive(true);
            _locService.Apply(slot.Label, LocKey.LevelsLocked);
          }
        }
      }
    }

  }
}
