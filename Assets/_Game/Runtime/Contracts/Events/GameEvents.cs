using System;

namespace GheGame.Contracts.Events
{
  /// <summary>Published when a puzzle level is won.</summary>
  public readonly struct LevelCompletedEvent
  {
    public readonly string LevelId;
    public readonly int LevelIndex;
    public readonly bool UsedHint;
    public readonly int CoinsEarned;

    public LevelCompletedEvent(string levelId, int levelIndex, bool usedHint, int coinsEarned)
    {
      LevelId = levelId;
      LevelIndex = levelIndex;
      UsedHint = usedHint;
      CoinsEarned = coinsEarned;
    }
  }

  /// <summary>Published whenever the player's coin balance changes.</summary>
  public readonly struct CoinBalanceChangedEvent
  {
    public readonly int NewBalance;

    public CoinBalanceChangedEvent(int newBalance)
    {
      NewBalance = newBalance;
    }
  }

  /// <summary>Published whenever the active UI language changes.</summary>
  public readonly struct LanguageChangedEvent
  {
    public readonly int LanguageCode;

    public LanguageChangedEvent(int languageCode)
    {
      LanguageCode = languageCode;
    }
  }

  /// <summary>Published when any cosmetic loadout slot changes.</summary>
  public readonly struct CosmeticEquippedEvent
  {
    public readonly string Category;
    public readonly string ItemId;

    public CosmeticEquippedEvent(string category, string itemId)
    {
      Category = category;
      ItemId = itemId;
    }
  }

  /// <summary>Published when a blocking UI modal opens or closes.</summary>
  public readonly struct ModalStateChangedEvent
  {
    public readonly string ModalId;
    public readonly bool IsOpen;

    public ModalStateChangedEvent(string modalId, bool isOpen)
    {
      ModalId = modalId;
      IsOpen = isOpen;
    }
  }

  /// <summary>Published when tutorial input locking changes.</summary>
  public readonly struct InputLockChangedEvent
  {
    public readonly bool IsLocked;

    public InputLockChangedEvent(bool isLocked)
    {
      IsLocked = isLocked;
    }
  }
}
