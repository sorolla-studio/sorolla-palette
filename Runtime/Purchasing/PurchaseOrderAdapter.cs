#if UNITY_PURCHASING_INSTALLED
using System.Linq;
using Sorolla.Palette.Adapters;
using UnityEngine.Purchasing;

namespace Sorolla.Palette.Purchasing
{
    internal readonly struct RawPurchaseData
    {
        public readonly string ProductId;
        public readonly string RawCurrency;
        public readonly decimal RawPrice;
        public readonly string TransactionId;
        public readonly string Receipt;
        public readonly string DedupKey;
        public readonly string StoreEnvironment;
        public readonly bool IsNonRenewingSubscription;

        public RawPurchaseData(string productId, string rawCurrency, decimal rawPrice, string transactionId,
            string receipt, string dedupKey, string storeEnvironment, bool isNonRenewingSubscription)
        {
            ProductId = productId;
            RawCurrency = rawCurrency;
            RawPrice = rawPrice;
            TransactionId = transactionId;
            Receipt = receipt;
            DedupKey = dedupKey;
            StoreEnvironment = storeEnvironment;
            IsNonRenewingSubscription = isNonRenewingSubscription;
        }
    }

    internal static class PurchaseOrderAdapter
    {
        const string Tag = "[Palette:PurchaseOrderAdapter]";

        public static RawPurchaseData? Extract(PendingOrder order)
        {
            var product = order?.CartOrdered?.Items()?.FirstOrDefault()?.Product;
            if (product == null) return null;

            var md = product.metadata;
            string transactionId = order.Info?.TransactionID;

            return new RawPurchaseData(
                productId: product.definition.storeSpecificId,
                rawCurrency: md?.isoCurrencyCode,
                rawPrice: md?.localizedPrice ?? 0m,
                transactionId: transactionId,
                receipt: order.Info?.Receipt,
                dedupKey: ResolveDedupKey(order, transactionId),
                storeEnvironment: ResolveStoreEnvironment(order),
                isNonRenewingSubscription: ResolveIsNonRenewingSubscription(order));
        }

        static string ResolveDedupKey(PendingOrder order, string transactionId)
        {
#if UNITY_IOS
            string original = order?.Info?.Apple?.OriginalTransactionID;
            if (!string.IsNullOrEmpty(original)) return original;
#endif
            return transactionId;
        }

        static string ResolveStoreEnvironment(PendingOrder order)
        {
#if UNITY_IOS
            return StoreEnvironmentResolver.DecodeJwsEnvironment(order?.Info?.Apple?.jwsRepresentation);
#else
            return null;
#endif
        }

        static bool ResolveIsNonRenewingSubscription(PendingOrder order)
        {
#if UNITY_IOS
            return StoreEnvironmentResolver.IsNonRenewingSubscription(order?.Info?.Apple?.jwsRepresentation);
#else
            return false;
#endif
        }

#if UNITY_IOS
        public static void LogApplePurchasePayload(PendingOrder order, string unifiedReceipt)
        {
            var apple = order?.Info?.Apple;
            if (apple == null)
            {
                PaletteLog.Verbose($"{Tag} Apple payload unavailable.");
                return;
            }

            PaletteLog.Vital($"{Tag} Apple payload " +
                $"unifiedReceipt={DescribePayload(unifiedReceipt)}, " +
                $"appReceipt={DescribePayload(apple.AppReceipt)}, " +
                $"jws={DescribePayload(apple.jwsRepresentation)}, " +
                $"originalTransactionId={PaletteLog.Present(apple.OriginalTransactionID)}, " +
                $"storeName='{apple.StoreName ?? "null"}'.");
        }
#else
        public static void LogApplePurchasePayload(PendingOrder order, string unifiedReceipt) { }
#endif

        static string DescribePayload(string value) =>
            string.IsNullOrEmpty(value) ? "missing" : $"present(len={value.Length})";
    }
}
#endif
