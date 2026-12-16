using System;
using System.Collections;
using System.Collections.Generic;
using GheGame.Game.Audio;
using GheGame.Game.Board;
using GheGame.Game.Economy;
using GheGame.Game.Gameplay;
using GheGame.Game.Localization;
using GheGame.Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.Shop
{
  [Serializable]
  public struct ShopItemIconEntry
  {
    public string itemId;
    public Sprite icon;
  }

  /// <summary>
  /// Coordinates Shop.unity: Scene-authored HUD &amp; tabs, Live 3D Stage preview + tide toggle,
  /// Object-Pooled ShopItemCard.prefab instances, Try-Before-You-Buy preview,
  /// and atomic Soft Currency purchases &amp; auto-equip.
  /// </summary>
  public sealed class ShopSceneController : MonoBehaviour
  {
    private static readonly string[] TabOrder =
    {
      ShopTabs.RiverTheme,
      ShopTabs.BoatSkin,
      ShopTabs.BoatProp,
      ShopTabs.VfxAndPerk
    };

    private static readonly string[] TabLabelKeys =
    {
      LocKey.ShopTabRiver,
      LocKey.ShopTabBoat,
      LocKey.ShopTabProp,
      LocKey.ShopTabVfx
    };

    private static readonly Color InkDark = new Color(0.176f, 0.129f, 0.094f, 1f);

    [Header("Scene & Stage References")]
    [SerializeField] private ShopPreviewStage3D previewStage;
    [SerializeField] private RadioWheelUI radioWheel;
    [SerializeField] private string mainMenuSceneName = SceneNames.MainMenu;

    [Header("Scene-Authored Top & Stage Controls")]
    [SerializeField] private Button btnBack;
    [SerializeField] private TMP_Text txtTitle;
    [SerializeField] private TMP_Text txtCoins;
    [SerializeField] private TMP_Text txtPreviewLabel;
    [SerializeField] private Button btnToggleTide;
    [SerializeField] private TMP_Text txtTideToggle;

    [Header("Category Tabs (Length 4)")]
    [SerializeField] private Button[] tabButtons = new Button[4];
    [SerializeField] private Image[] tabImages = new Image[4];
    [SerializeField] private TMP_Text[] tabTexts = new TMP_Text[4];

    [Header("Pooled Card Grid")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private Transform gridContent;
    [SerializeField] private ShopItemCardView cardPrefab;

    [Header("Toast Banner")]
    [SerializeField] private GameObject toastGo;
    [SerializeField] private CanvasGroup toastGroup;
    [SerializeField] private TMP_Text txtToast;

    [Header("Style Sprites & Item Icons")]
    [SerializeField] private Sprite sprBtnGreen;
    [SerializeField] private Sprite sprBtnAmber;
    [SerializeField] private Sprite sprBtnCream;
    [SerializeField] private Sprite sprIconCoin;
    [SerializeField] private Sprite sprIconCheck;
    [SerializeField] private Sprite sprIconFallback;
    [SerializeField] private ShopItemIconEntry[] itemIcons;

    private EconomyService _economy;
    private ShopService _shop;
    private ShopItemCardView.StyleAssets _cardAssets;
    private readonly Dictionary<string, Sprite> _iconMap = new Dictionary<string, Sprite>(20, StringComparer.Ordinal);
    private readonly List<ShopItemCardView> _cardPool = new List<ShopItemCardView>(8);

    private Coroutine _toastRoutine;
    private int _activeTabIndex;
    private string _previewRiverId;
    private string _previewBoatId;
    private string _previewPropId;
    private string _previewVfxId;
    private string _selectedPreviewCardId = string.Empty;

    private void Awake()
    {
      _economy = EconomyServiceBridge.Economy;
      _shop = EconomyServiceBridge.Shop;

      if (previewStage == null) previewStage = FindObjectOfType<ShopPreviewStage3D>();
      if (radioWheel == null) radioWheel = GetComponentInChildren<RadioWheelUI>(true);

      _cardAssets = new ShopItemCardView.StyleAssets
      {
        BtnGreen = sprBtnGreen,
        BtnAmber = sprBtnAmber,
        BtnCream = sprBtnCream,
        IconCoin = sprIconCoin,
        IconCheck = sprIconCheck
      };

      if (itemIcons != null)
      {
        for (int i = 0; i < itemIcons.Length; i++)
        {
          if (!string.IsNullOrEmpty(itemIcons[i].itemId) && itemIcons[i].icon != null)
          {
            _iconMap[itemIcons[i].itemId] = itemIcons[i].icon;
          }
        }
      }

      if (btnBack != null) btnBack.onClick.AddListener(OnBackClicked);
      if (btnToggleTide != null) btnToggleTide.onClick.AddListener(OnToggleTideClicked);

      for (int i = 0; i < tabButtons.Length; i++)
      {
        if (tabButtons[i] == null) continue;
        int idx = i;
        tabButtons[i].onClick.AddListener(() => SelectTab(idx, refreshStage: true));
      }

      if (toastGo != null) toastGo.SetActive(false);

      if (radioWheel != null)
      {
        radioWheel.SetToastCallback((msg, duration) => ShowToast(msg, duration));
      }
    }

    private void OnEnable()
    {
      _economy.OnBalanceChanged += HandleBalanceChanged;
      _economy.OnLoadoutChanged += HandleLoadoutChanged;
      LocalizationUtils.OnLanguageChanged += ApplyLocalization;
    }

    private void OnDisable()
    {
      _economy.OnBalanceChanged -= HandleBalanceChanged;
      _economy.OnLoadoutChanged -= HandleLoadoutChanged;
      LocalizationUtils.OnLanguageChanged -= ApplyLocalization;
    }

    private void OnDestroy()
    {
      if (btnBack != null) btnBack.onClick.RemoveAllListeners();
      if (btnToggleTide != null) btnToggleTide.onClick.RemoveAllListeners();
      if (tabButtons != null)
      {
        for (int i = 0; i < tabButtons.Length; i++)
        {
          if (tabButtons[i] != null) tabButtons[i].onClick.RemoveAllListeners();
        }
      }

      // Ensure any unowned Try-Before-You-Buy Wake VFX preview never leaks into Gameplay
      if (_shop != null)
      {
        GameplayVFX.ApplyWakeVfxSpec(_shop.GetEquippedWakeVfx());
      }
      CosmeticThemeApplier.ClearMaterialCache();
      ShopPropMeshFactory.ClearMaterialCache();
    }

    private void Start()
    {
      ResetPreviewToEquipped();
      SelectTab(0, refreshStage: true);
      UpdateCoinsDisplay(_economy.Coins);
      ApplyLocalization();
    }

    private void Update()
    {
      if (Input.GetKeyDown(KeyCode.Escape) && !CloudTransition.IsTransitioning && !RadioWheelUI.IsModalOpen)
      {
        OnBackClicked();
      }
    }

    private void SelectTab(int tabIndex, bool refreshStage)
    {
      _activeTabIndex = Mathf.Clamp(tabIndex, 0, TabOrder.Length - 1);
      if (refreshStage)
      {
        ResetPreviewToEquipped();
      }

      for (int i = 0; i < tabButtons.Length; i++)
      {
        bool active = i == _activeTabIndex;
        if (i < tabImages.Length && tabImages[i] != null)
        {
          if (active && sprBtnGreen != null) tabImages[i].sprite = sprBtnGreen;
          else if (!active && sprBtnCream != null) tabImages[i].sprite = sprBtnCream;
          tabImages[i].type = tabImages[i].sprite != null && tabImages[i].sprite.border.sqrMagnitude > 0f
            ? Image.Type.Sliced
            : Image.Type.Simple;
          tabImages[i].pixelsPerUnitMultiplier = 1.56f;
          tabImages[i].color = active ? Color.white : new Color(0.96f, 0.92f, 0.84f, 0.96f);
        }
        if (i < tabTexts.Length && tabTexts[i] != null)
        {
          tabTexts[i].color = active ? Color.white : InkDark;
        }
      }

      if (previewStage != null)
      {
        bool onVfxTab = string.Equals(TabOrder[_activeTabIndex], ShopTabs.VfxAndPerk, StringComparison.Ordinal);
        previewStage.SetShowAmbientVfx(onVfxTab);
      }

      RebuildGridCards();
      if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
    }

    private void RebuildGridCards()
    {
      if (cardPrefab == null || gridContent == null) return;

      string tabId = TabOrder[_activeTabIndex];
      IReadOnlyList<ShopItemDef> items = _shop.GetItemsByTab(tabId);

      // Pure Object Pool: reuse instantiated ShopItemCard.prefab views across tab switches
      while (_cardPool.Count < items.Count)
      {
        ShopItemCardView card = Instantiate(cardPrefab, gridContent);
        card.name = $"ShopItemCard_{_cardPool.Count}";
        card.Initialize(OnCardPreviewClicked, OnCardActionClicked);
        _cardPool.Add(card);
      }

      for (int i = 0; i < _cardPool.Count; i++)
      {
        bool visible = i < items.Count;
        _cardPool[i].gameObject.SetActive(visible);
        if (visible)
        {
          ShopItemDef item = items[i];
          bool isPreview = string.Equals(item.id, _selectedPreviewCardId, StringComparison.Ordinal);
          Sprite icon = ResolveItemIcon(item.id);
          _cardPool[i].Bind(item, icon, _cardAssets, _economy, isPreview);
        }
      }
    }

    private Sprite ResolveItemIcon(string itemId)
    {
      if (!string.IsNullOrEmpty(itemId) && _iconMap.TryGetValue(itemId, out Sprite spr) && spr != null)
      {
        return spr;
      }
      return sprIconFallback;
    }

    private void OnCardPreviewClicked(ShopItemDef item)
    {
      if (item == null) return;
      AudioManager.PlayButtonClick();

      _selectedPreviewCardId = item.id;
      switch (item.category)
      {
        case ShopCategories.RiverTheme:
          _previewRiverId = item.id;
          break;
        case ShopCategories.BoatSkin:
          _previewBoatId = item.id;
          break;
        case ShopCategories.BoatProp:
          _previewPropId = item.id;
          break;
        case ShopCategories.WakeVfx:
          _previewVfxId = item.id;
          break;
      }

      PushPreviewToStage();
      if (item.category == ShopCategories.WakeVfx && previewStage != null)
      {
        previewStage.SetShowAmbientVfx(true);
        previewStage.TriggerPreviewCelebration();
      }
      RebuildGridCards();
    }

    private void OnCardActionClicked(ShopItemDef item)
    {
      if (item == null) return;

      _selectedPreviewCardId = item.id;

      if (string.Equals(item.category, ShopCategories.Consumable, StringComparison.Ordinal))
      {
        HandleConsumablePurchase(item);
        return;
      }

      if (_economy.IsOwned(item.id))
      {
        if (_shop.TryEquip(item.id))
        {
          AudioManager.PlayDockSuccess();
          ResetPreviewToEquipped();
          _selectedPreviewCardId = item.id;
          RebuildGridCards();
          ShowToast(LocalizationUtils.Format(LocKey.ShopToastEquipped, LocalizationUtils.Get(item.nameKey)));
          previewStage?.TriggerPreviewCelebration();
        }
        return;
      }

      PurchaseResult res = _shop.TryPurchase(item.id, autoEquipCosmetic: true);
      if (res.Status == PurchaseStatus.Success)
      {
        AudioManager.PlayCoinReward(0.88f);
        HapticFeedback.MediumTap();
        ResetPreviewToEquipped();
        _selectedPreviewCardId = item.id;
        RebuildGridCards();
        ShowToast(LocalizationUtils.Format(LocKey.ShopToastBought, LocalizationUtils.Get(item.nameKey)));
        previewStage?.TriggerPreviewCelebration();
      }
      else if (res.Status == PurchaseStatus.InsufficientCoins)
      {
        AudioManager.PlayBudgetEmpty();
        HapticFeedback.ErrorBuzz();
        ShakeCardForItem(item.id);
        ShowToast(LocalizationUtils.Format(LocKey.ShopToastNeedCoins, res.MissingCoins));
      }
    }

    private void HandleConsumablePurchase(ShopItemDef item)
    {
      PurchaseResult res = _shop.TryPurchase(item.id, autoEquipCosmetic: false);
      if (res.Status == PurchaseStatus.Success)
      {
        AudioManager.PlayDockSuccess();
        HapticFeedback.MediumTap();
        int maxStack = item.consumable != null && item.consumable.maxStack > 0
          ? item.consumable.maxStack
          : _economy.MaxStreakFreezes;
        ShowToast(LocalizationUtils.Format(LocKey.ShopToastFreezeBought, _economy.StreakFreezes, maxStack));
        RebuildGridCards();
      }
      else if (res.Status == PurchaseStatus.StackFull)
      {
        AudioManager.PlayBudgetEmpty();
        ShakeCardForItem(item.id);
        int maxStack = item.consumable != null && item.consumable.maxStack > 0
          ? item.consumable.maxStack
          : _economy.MaxStreakFreezes;
        ShowToast(LocalizationUtils.Format(LocKey.ShopToastFreezeFull, maxStack));
      }
      else if (res.Status == PurchaseStatus.InsufficientCoins)
      {
        AudioManager.PlayBudgetEmpty();
        HapticFeedback.ErrorBuzz();
        ShakeCardForItem(item.id);
        ShowToast(LocalizationUtils.Format(LocKey.ShopToastNeedCoins, res.MissingCoins));
      }
    }

    private void ShakeCardForItem(string itemId)
    {
      for (int i = 0; i < _cardPool.Count; i++)
      {
        if (_cardPool[i].gameObject.activeSelf &&
            _cardPool[i].BoundItem != null &&
            string.Equals(_cardPool[i].BoundItem.id, itemId, StringComparison.Ordinal))
        {
          _cardPool[i].PlayShakeFeedback();
          break;
        }
      }
    }

    private void OnToggleTideClicked()
    {
      AudioManager.PlayButtonClick();
      if (previewStage != null)
      {
        previewStage.ToggleTide();
      }
      UpdateTideButtonText();
    }

    private void OnBackClicked()
    {
      if (CloudTransition.IsTransitioning) return;
      AudioManager.PlayButtonClick();
      CloudTransition.TransitionToScene(mainMenuSceneName, unloadUnusedAssets: true);
    }

    private void ResetPreviewToEquipped()
    {
      _previewRiverId = _economy.EquippedRiverTheme;
      _previewBoatId = _economy.EquippedBoatSkin;
      _previewPropId = _economy.EquippedBoatProp;
      _previewVfxId = _economy.EquippedWakeVfx;
      _selectedPreviewCardId = GetEquippedIdForActiveTab();
      PushPreviewToStage();
    }

    private string GetEquippedIdForActiveTab()
    {
      switch (TabOrder[_activeTabIndex])
      {
        case ShopTabs.RiverTheme: return _economy.EquippedRiverTheme;
        case ShopTabs.BoatSkin: return _economy.EquippedBoatSkin;
        case ShopTabs.BoatProp: return _economy.EquippedBoatProp;
        case ShopTabs.VfxAndPerk: return _economy.EquippedWakeVfx;
        default: return string.Empty;
      }
    }

    private void PushPreviewToStage()
    {
      if (previewStage == null) return;
      ShopItemDef riverItem = _shop.GetItem(_previewRiverId);
      ShopItemDef boatItem = _shop.GetItem(_previewBoatId);
      ShopItemDef propItem = _shop.GetItem(_previewPropId);
      ShopItemDef vfxItem = _shop.GetItem(_previewVfxId);

      previewStage.PreviewLoadout(
        riverItem != null ? riverItem.river : _shop.GetEquippedRiverTheme(),
        _previewBoatId,
        boatItem != null ? boatItem.boat : _shop.GetEquippedBoatSkin(),
        _previewPropId,
        propItem != null ? propItem.prop : _shop.GetEquippedBoatProp(),
        vfxItem != null ? vfxItem.vfx : _shop.GetEquippedWakeVfx());

      UpdatePreviewNameLabel();
    }

    private void HandleBalanceChanged(int coins)
    {
      UpdateCoinsDisplay(coins);
      RebuildGridCards();
    }

    private void HandleLoadoutChanged()
    {
      RebuildGridCards();
    }

    private void UpdateCoinsDisplay(int coins)
    {
      if (txtCoins != null) txtCoins.text = coins.ToString("N0");
    }

    private void ApplyLocalization()
    {
      LocalizationUtils.Apply(txtTitle, LocKey.ShopTitle);
      for (int i = 0; i < tabTexts.Length && i < TabLabelKeys.Length; i++)
      {
        LocalizationUtils.Apply(tabTexts[i], TabLabelKeys[i]);
      }
      UpdateTideButtonText();
      UpdatePreviewNameLabel();
      RebuildGridCards();
    }

    private void UpdateTideButtonText()
    {
      if (txtTideToggle == null) return;
      bool high = previewStage == null || previewStage.IsHighTide;
      LocalizationUtils.Apply(txtTideToggle, high ? LocKey.ShopTideHighBtn : LocKey.ShopTideLowBtn);
    }

    private void UpdatePreviewNameLabel()
    {
      if (txtPreviewLabel == null) return;
      ShopItemDef active = _shop.GetItem(_selectedPreviewCardId)
        ?? _shop.GetEquippedItem(ShopCategories.RiverTheme);
      string name = active != null ? LocalizationUtils.Get(active.nameKey) : string.Empty;
      txtPreviewLabel.text = LocalizationUtils.Format(LocKey.ShopPreviewing, name);
    }

    private void ShowToast(string message, float holdDuration = 2.0f)
    {
      if (toastGo == null || txtToast == null) return;
      txtToast.text = message ?? string.Empty;
      if (_toastRoutine != null) StopCoroutine(_toastRoutine);
      _toastRoutine = StartCoroutine(ToastRoutine(Mathf.Max(0.8f, holdDuration)));
    }

    private IEnumerator ToastRoutine(float hold)
    {
      toastGo.SetActive(true);
      if (toastGroup != null) toastGroup.alpha = 0f;

      float fadeIn = 0.16f;
      float e = 0f;
      while (e < fadeIn)
      {
        e += Time.unscaledDeltaTime;
        if (toastGroup != null) toastGroup.alpha = Mathf.Clamp01(e / fadeIn);
        yield return null;
      }
      if (toastGroup != null) toastGroup.alpha = 1f;

      e = 0f;
      while (e < hold)
      {
        e += Time.unscaledDeltaTime;
        yield return null;
      }

      float fadeOut = 0.22f;
      e = 0f;
      while (e < fadeOut)
      {
        e += Time.unscaledDeltaTime;
        if (toastGroup != null) toastGroup.alpha = 1f - Mathf.Clamp01(e / fadeOut);
        yield return null;
      }

      toastGo.SetActive(false);
      _toastRoutine = null;
    }
  }
}
