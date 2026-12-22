# Runtime/Purchasing

Why the code is the way it is, kept word for word from the comments that said it.

## Governs: Runtime/Purchasing/Palette.PurchaseTracking.cs (Palette.TrackPurchase)

<summary>
    <b>Canonical Unity IAP v5 path.</b> Track a purchase from a <see cref="PendingOrder"/>
    received in <c>StoreController.OnPurchasePending</c>.
    Call this <b>before</b> <c>StoreController.ConfirmPurchase(order)</c> - per Unity IAP v5.2
    (https://docs.unity3d.com/Packages/com.unity.purchasing@5.2/api/UnityEngine.Purchasing.IOrderInfo.html),
    for consumables <c>Order.Info.TransactionID</c> and <c>Order.Info.Receipt</c> are cleared after confirmation.
    Tracking at OnPurchasePending is the only point that captures transactionId reliably on consumables.
</summary>
<param name="order">PendingOrder from <c>StoreController.OnPurchasePending</c>.</param>
<remarks>
    Internal since 3.14.1 - <see cref="AttachPurchaseTracking"/> is the only supported integration path
    and subscribes this method to <c>OnPurchasePending</c> on the studio's behalf.
</remarks>

Defensive: Firebase strips `value` when `currency` is non-ISO (firebase_error=19,
error_value="currency" observed in BQ); MMPs reject non-ISO outright. Drop rather
than forward corrupt revenue.

## Governs: Runtime/Purchasing/Palette.PurchaseTracking.cs (Palette.TrackPurchase.ToUpperInvariant)

Uppercase so a lowercase ISO code (e.g. "usd") is forwarded canonically. The gate
below is case-insensitive, but Firebase/GA4 and MMPs expect uppercase ISO-4217 and
would otherwise reject or fail to join the lowercased value (DR-28).

## Governs: Runtime/Purchasing/Palette.PurchaseTracking.cs (Palette.TrackPurchase.TrackPurchase)

Firebase strips `value` server-side on non-ISO currency (observed:
firebase_error=19, error_value="currency" in BQ), and MMPs reject
outright. Drop rather than forward corrupt revenue.

## Governs: Runtime/Purchasing/Palette.PurchaseTracking.cs (Palette.TrackPurchase.IsNullOrEmpty)

Validation passed: now enforce dedup so analytics fan-out fires at most once per purchase.
Placed AFTER validation so a bad-payload first call doesn't burn the dedup slot for a corrected retry.
Key prefers the caller-supplied original-transaction id, else the transaction id (DR-01/DR-07).
Two-phase: check here, COMMIT only after the fan-out runs (PurchaseDedupLedger.Commit) so a
dropped/never-run queued fan-out doesn't permanently dedup-away a real purchase (B-5).

## Governs: Runtime/Purchasing/Palette.PurchaseTracking.cs (Palette.TrackPurchase.Round)

GA expects amount in cents (100x display price across all currencies, incl. JPY).
Math.Round avoids floating-point truncation (0.99 * 100 = 98.99999 -> 98 without rounding).
GA's business amount is an int; clamp so a very-high-denomination amount (e.g. large
VND/IDR purchases) can't silently overflow to a wrong/negative value (B-19).

## Governs: Runtime/Purchasing/Palette.PurchaseTracking.cs (Palette.ReportPurchaseDataQualityFailure)

Single builder for the purchase data-quality-failure diagnostic event so both TrackPurchase
overloads report the same shape instead of two independently drifting payloads.

## Governs: Runtime/Purchasing/StoreEnvironmentResolver.cs (StoreEnvironmentResolver.IsNonRenewingSubscription)

Adjust refuses to verify an App Store non-renewing subscription (20043 "invalid purchase flow") and leaves refused
revenue out of its reports. A plain trackEvent carrying both the product ID and the transaction ID is left out too; with
the product ID alone it counts, so this path never sets the transaction ID. Verification also kept sandbox sales out, so
here Palette does it.

## Governs: Runtime/Purchasing/PurchaseDedupLedger.cs (PurchaseDedupLedger)

<summary>
    Cross-restart purchase dedup for the entire TrackPurchase fan-out (DR-01). Unity IAP v5
    re-delivers an unconfirmed purchase by re-firing OnPurchasePending on the NEXT app launch
    (Unity-documented crash-replay), so an in-memory-only set would let the same purchase
    inflate revenue once per restart while the docs claim crash-replay immunity. The
    committed set is persisted to PlayerPrefs so dedup survives process death and the
    immunity is real.

    The dedup key (DR-07) prefers the store's original-transaction id when the caller
    supplies one, so an iOS restore / re-delivery of a non-consumable (new TransactionID,
    same OriginalTransactionID) is recognised as already-counted instead of new revenue.
    Assumption (hyper-casual portfolio): products are consumables + one-shot
    non-consumables, NOT auto-renewable subscriptions. Subscriptions share an
    OriginalTransactionID across renewals, so this key would collapse legitimate renewal
    revenue. Revisit before shipping a subscription product.
</summary>

## Governs: Runtime/Purchasing/PurchaseDedupLedger.cs (PurchaseDedupLedger.ProcessedTxMax)

Bound the persisted set so PlayerPrefs stays small; FIFO eviction of the oldest ids.
Crash-replay re-delivery happens on the immediate next launch, far inside this window,
so eviction never reopens the replay hole it closes.

## Governs: Runtime/Purchasing/PurchaseDedupLedger.cs (PurchaseDedupLedger.s_inFlightTxIds)

Keys that passed the dedup check and were queued but have NOT yet been committed to the
persisted ledger (commit happens only after the fan-out actually runs - B-5). In-memory
only: if a queued fan-out is dropped (queue cap) or never runs, the key never persists, so
a next-launch re-delivery re-fires instead of being deduped into permanent revenue loss.
Caveat: a same-session re-delivery of such a dropped key stays deduped until next launch;
the queue-overflow window that causes this is rare and the next-launch recovery is the
safe direction (re-fire over silent loss).

## Governs: Runtime/Purchasing/PurchaseDedupLedger.cs (PurchaseDedupLedger.RuntimeInitializeOnLoadMethod)

Enter-Play-Mode-Options (domain reload disabled) keeps statics between play sessions, so a
cached ledger would diverge from PlayerPrefs. Reset so the next run re-reads disk (B-10).

## Governs: Runtime/Purchasing/PurchaseOrderAdapter.cs (PurchaseOrderAdapter.ResolveDedupKey)

Resolves the stable dedup identity for a purchase. On iOS, StoreKit's
OriginalTransactionID points back to the first purchase of a non-consumable, so a
restore / re-delivery shares it (while TransactionID is fresh). For consumables each
purchase gets its own original, so distinct buys stay distinct. Falls back to
transactionId when no original is available (Android, undecodable).

## Governs: Runtime/Purchasing/PurchaseOrderAdapter.cs (PurchaseOrderAdapter.ResolveStoreEnvironment)

Resolves the store's reported environment for the purchase. On iOS, this is decoded
from the StoreKit JWS `environment` claim, independent of build type (TestFlight is a
release build but transacts against "sandbox"). This is still an unverified client
label, not receipt validation. Returns null on Android / other, where there is no
reliable client-side sandbox signal (that is a server-side Play Developer API
determination), so the event is labelled "unknown" rather than guessed.

## Governs: Runtime/Purchasing/StoreEnvironmentResolver.cs (StoreEnvironmentResolver.DecodeJwsEnvironment)

<summary>
    Apple's jwsRepresentation is a JWS compact token (header.payload.signature, base64url).
    The decoded payload JSON carries an `environment` claim: "Production"|"Sandbox"|"Xcode"
    (App Store Server API environment field). This is a client-observed label only: we do
    not verify the signature here, and canonical revenue still needs server-side / Adjust
    verification. Returns a bounded lower-case value, or null if absent/undecodable.
</summary>
