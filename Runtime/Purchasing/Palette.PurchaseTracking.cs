using System;
using System.Collections.Generic;
using UnityEngine;
using Sorolla.Palette.Adapters;
using Sorolla.Palette.Purchasing;
#if GAMEANALYTICS_INSTALLED
using GameAnalyticsSDK;
#endif
#if UNITY_PURCHASING_INSTALLED
using UnityEngine.Purchasing;
#endif

namespace Sorolla.Palette
{
    public static partial class Palette
    {
#if UNITY_PURCHASING_INSTALLED
        internal static void TrackPurchase(PendingOrder order)
        {
            if (order == null)
            {
                PaletteLog.Warning($"{Tag} TrackPurchase(PendingOrder): null order - skipping.");
                return;
            }

            RawPurchaseData? raw = PurchaseOrderAdapter.Extract(order);
            if (raw == null)
            {
                PaletteLog.Warning($"{Tag} TrackPurchase(PendingOrder): empty cart - skipping.");
                return;
            }

            PurchaseOrderAdapter.LogApplePurchasePayload(order, raw.Value.Receipt);

            if (raw.Value.RawPrice <= 0m || !IsIso4217(raw.Value.RawCurrency))
            {
                SorollaDiagnostics.RecordPurchaseDropped(
                    $"TrackPurchase(PendingOrder): invalid metadata for product_id='{raw.Value.ProductId}'");
                PaletteLog.Error($"{Tag} TrackPurchase(PendingOrder): invalid metadata - " +
                    $"product_id='{raw.Value.ProductId}', localizedPrice={raw.Value.RawPrice}, isoCurrencyCode='{raw.Value.RawCurrency}'. " +
                    $"Dropping event.");
                ReportPurchaseDataQualityFailure(
                    reason: raw.Value.RawPrice <= 0m ? "non_positive_price" : "non_iso_currency",
                    productId: raw.Value.ProductId,
                    rawCurrency: raw.Value.RawCurrency,
                    rawPrice: (double)raw.Value.RawPrice,
                    source: "pending_order");
                return;
            }

            string purchaseToken = null;
            if (!string.IsNullOrEmpty(raw.Value.Receipt))
            {
                ParsedReceipt parsed = ReceiptParser.Parse(raw.Value.Receipt);
                purchaseToken = parsed.PurchaseToken;
            }

            TrackPurchase(
                amount:           (double)raw.Value.RawPrice,
                currency:         raw.Value.RawCurrency,
                productId:        raw.Value.ProductId,
                transactionId:    raw.Value.TransactionId,
                purchaseToken:    purchaseToken,
                storeEnvironment: raw.Value.StoreEnvironment,
                dedupKey:         raw.Value.DedupKey,
                isNonRenewingSubscription: raw.Value.IsNonRenewingSubscription);
        }

#endif

        internal static void TrackPurchase(double amount, string currency = "USD",
            string productId = null, string transactionId = null, string purchaseToken = null,
            string storeEnvironment = null, string dedupKey = null, bool isNonRenewingSubscription = false)
        {
            if (amount <= 0)
            {
                SorollaDiagnostics.RecordPurchaseDropped($"TrackPurchase: non-positive amount ({amount}) - dropping event");
                PaletteLog.Warning($"{Tag} TrackPurchase: non-positive amount ({amount}) - dropping event. " +
                    $"Pass the local price paid (e.g. Product.metadata.localizedPrice), not a tier index. " +
                    $"Recommended: Palette.AttachPurchaseTracking(store), which derives this automatically from Unity IAP.");
                return;
            }
            currency = currency?.ToUpperInvariant();
            if (!IsIso4217(currency))
            {
                SorollaDiagnostics.RecordPurchaseDropped($"TrackPurchase: currency '{currency}' is not ISO 4217 - dropping event");
                PaletteLog.Error($"{Tag} TrackPurchase: currency '{currency}' is not ISO 4217 - dropping event. " +
                    $"Pass Product.metadata.isoCurrencyCode or use Palette.AttachPurchaseTracking(store).");
                ReportPurchaseDataQualityFailure(
                    reason: "non_iso_currency_lowlevel",
                    productId: productId,
                    rawCurrency: currency,
                    rawPrice: amount,
                    source: "lowlevel");
                return;
            }

            string effectiveDedupKey = !string.IsNullOrEmpty(dedupKey) ? dedupKey : transactionId;
            if (!PurchaseDedupLedger.TryBegin(effectiveDedupKey))
            {
                PaletteLog.Warning($"{Tag} TrackPurchase: duplicate purchase detected (dedupKey={PaletteLog.Present(effectiveDedupKey)}) - dropping duplicate event. " +
                    $"Unity IAP v5 can re-deliver purchases (Google Play in-session double on OnPurchaseConfirmed, " +
                    $"or OnPurchasePending crash-replay across restarts per Unity docs). Dedup is persisted so " +
                    $"the fan-out fires once per purchase even after a restart.");
                SorollaDiagnostics.RecordDuplicatePurchase();
                return;
            }

            storeEnvironment = StoreEnvironmentResolver.NormalizeStoreEnvironment(storeEnvironment);

            SorollaDiagnostics.RecordPurchaseAccepted();
            PaletteLog.Vital($"{Tag} TrackPurchase: accepted product_id='{productId ?? "unknown"}', currency='{currency}', transactionId={PaletteLog.Present(transactionId)}, purchaseToken={PaletteLog.Present(purchaseToken)}, storeEnvironment='{storeEnvironment}'.");

            QueueOrExecute(() =>
            {
                SorollaDiagnostics.RecordEventDispatch("purchase", "purchase", new Dictionary<string, object>
                {
                    { "product_id", productId ?? "unknown" },
                    { "value", amount },
                    { "currency", currency },
                    { "transaction_id", transactionId },
                    { "purchase_token", purchaseToken },
                    { "store_environment", storeEnvironment },
                });

#if SOROLLA_ADJUST_ENABLED && ADJUST_SDK_INSTALLED
                if (string.IsNullOrEmpty(Config?.adjustPurchaseEventToken))
                    PaletteLog.WarningOnce("purchase.adjust.token_missing", $"{Tag} TrackPurchase: Adjust purchase event token not configured; Adjust purchase revenue skipped.");
                else if (!isNonRenewingSubscription)
                    AdjustAdapter.TrackPurchase(Config.adjustPurchaseEventToken, amount, currency,
                        productId, transactionId, purchaseToken);
                else if (storeEnvironment == "production" || Config.adjustSandboxMode)
                    AdjustAdapter.TrackPurchaseUnverified(Config.adjustPurchaseEventToken, amount, currency,
                        productId, transactionId);
                else
                    PaletteLog.Vital($"{Tag} TrackPurchase: '{productId}' is a {storeEnvironment} non-renewing subscription - not sent to Adjust production, which cannot tell it from a real sale.");
#endif

#if FIREBASE_ANALYTICS_INSTALLED
                FirebaseAdapter.TrackPurchase(productId, amount, currency, transactionId, storeEnvironment);
#endif

#if GAMEANALYTICS_INSTALLED
                double cents = Math.Round(amount * 100);
                int amountInCents = cents >= int.MaxValue ? int.MaxValue : (int)cents;
                if (cents >= int.MaxValue)
                    PaletteLog.WarningOnce("purchase.ga.amount_overflow", $"{Tag} TrackPurchase: amount {amount} {currency} exceeds GameAnalytics' integer cent limit; clamped for GA only. Firebase/Adjust receive the exact value.");
                string gaItemId = string.IsNullOrEmpty(productId) ? "unknown" : productId;
                GameAnalyticsAdapter.TrackBusinessEvent(currency, amountInCents, "iap", gaItemId, null);
#endif

                PurchaseDedupLedger.Commit(effectiveDedupKey);
            });
        }

        static bool IsIso4217(string c) =>
            !string.IsNullOrEmpty(c) && c.Length == 3
            && char.IsLetter(c[0]) && char.IsLetter(c[1]) && char.IsLetter(c[2]);

        static void ReportPurchaseDataQualityFailure(string reason, string productId, string rawCurrency, double rawPrice, string source)
        {
#if FIREBASE_ANALYTICS_INSTALLED
            FirebaseAdapter.TrackEvent("sorolla_purchase_data_quality_failure", new Dictionary<string, object>
            {
                { "reason", reason },
                { "raw_currency", rawCurrency ?? "null" },
                { "raw_price", rawPrice },
                { "product_id", productId ?? "null" },
                { "platform", Application.platform.ToString() },
                { "source", source },
            });
#endif
        }
    }
}
