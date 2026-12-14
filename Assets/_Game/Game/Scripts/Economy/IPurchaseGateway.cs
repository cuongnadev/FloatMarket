using System;

namespace GheGame.Game.Economy
{
  public enum GatewayResultStatus
  {
    Succeeded = 0,
    Cancelled = 1,
    Failed = 2,
    NotAvailableOffline = 3
  }

  public struct PurchaseGatewayResult
  {
    public GatewayResultStatus Status;
    public string ProductId;
    public string TransactionId;
    public string ErrorMessage;
  }

  /// <summary>
  /// Phase 2B extension point for Unity IAP store transactions (hard-currency bundles, supporter packs).
  /// ShopService depends only on this interface, allowing Phase 2A to stay 100% offline-first.
  /// </summary>
  public interface IPurchaseGateway
  {
    bool IsAvailable { get; }
    void PurchaseProduct(string productId, Action<PurchaseGatewayResult> onCompleted);
  }

  /// <summary>
  /// Phase 2B extension point for Rewarded Ads (e.g., watch an ad for 2x Daily Coins or Streak Recovery).
  /// </summary>
  public interface IRewardedAdGateway
  {
    bool IsAdReady { get; }
    void ShowRewardedAd(string placementId, Action<bool> onCompleted);
  }

  /// <summary>Offline stub implementation shipped in Phase 2A for both PC and mobile offline builds.</summary>
  public sealed class OfflineStubGateway : IPurchaseGateway, IRewardedAdGateway
  {
    public bool IsAvailable => false;
    public bool IsAdReady => false;

    public void PurchaseProduct(string productId, Action<PurchaseGatewayResult> onCompleted)
    {
      onCompleted?.Invoke(new PurchaseGatewayResult
      {
        Status = GatewayResultStatus.NotAvailableOffline,
        ProductId = productId ?? string.Empty,
        TransactionId = string.Empty,
        ErrorMessage = "Offline build (Phase 2A): IAP disabled."
      });
    }

    public void ShowRewardedAd(string placementId, Action<bool> onCompleted)
    {
      onCompleted?.Invoke(false);
    }
  }
}
