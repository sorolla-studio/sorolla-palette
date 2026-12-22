# Runtime

Why the code is the way it is, kept word for word from the comments that said it.

## Governs: Runtime/ConsentCoordinator.cs (ConsentCoordinator.ConsentSignals)

<summary>
    Resolved consent decision fanned out to every vendor. Four real signals exist in the
    code: analytics (broad), ad_storage (GDPR/UMP ad consent), ad_personalization
    (== ad_user_data; ad consent AND iOS ATT, gated on ads being present), and
    advertiserTracking (Facebook attribution; ad consent AND iOS ATT but NOT gated on ads
    being present, so Prototype still attributes installs). One <see cref="Resolve"/>
    produces this, one <see cref="ApplyConsent"/> consumes it, so the boot path and every
    later re-resolution share a single source of truth.
</summary>

## Governs: Runtime/ConsentCoordinator.cs (ConsentCoordinator.Resolve)

<summary>
    The one place consent rules live. <paramref name="adsPresent"/> is whether the
    MAX/Full ad module is compiled in; in Prototype it is false so ad signals can never
    be granted (no ad-consent basis, no ads: the compliant default).
</summary>

## Governs: Runtime/ConsentCoordinator.cs (ConsentCoordinator.Resolve.analytics)

Analytics is broader than ad consent: granted for everyone EXCEPT a confirmed GDPR
decline, so installs/first_open stay countable for non-GDPR (NotApplicable),
undetermined geography (Required/Unknown), and consenting (Obtained) users.

## Governs: Runtime/ConsentCoordinator.cs (ConsentCoordinator.Resolve.adPersonalization)

ad_personalization / ad_user_data additionally require the TCF ad purposes (see
AdPurposesGranted) and ATT authorization on iOS (personalized ads need BOTH consent AND
ATT). AttStatus returns Authorized off-iOS, so ATT drops out on Android.

## Governs: Runtime/ConsentCoordinator.cs (ConsentCoordinator.Resolve.advertiserTracking)

Facebook advertiser tracking is ATTRIBUTION, not in-app ad serving: it follows the
GDPR ad-consent decision and iOS ATT, but is NOT gated on ads being present, so a
Prototype build (FB used solely for attribution, no in-app ads) still attributes
installs when ATT-authorized. Reproduces pre-unification FB behavior on both paths:
Full -> (GDPR ad consent AND ATT); Prototype -> ATT only (GDPR NotApplicable, no UMP flow).

## Governs: Runtime/ConsentCoordinator.cs (ConsentCoordinator)

<summary>
    The GDPR decision, read from the IAB TCF record Google UMP keeps on the device. Unknown
    until the consent flow first reads it, so ad signals stay denied at boot (Full). Without the
    MAX module there is no UMP flow and no ads to gate: NotApplicable, never re-read.
</summary>

<summary>
    Whether the TCF record grants the ad purposes behind the personalized-ad signals. Google's
    Consent Mode mapping grounds ad_personalization on Purposes 3 and 4 and ad_user_data on 1
    and 7; one signal feeds both, so all four. True when the record holds no answer (outside
    GDPR, or not asked yet): <see cref="Status"/> alone decides then.
</summary>

## Governs: Runtime/ConsentCoordinator.cs (ConsentCoordinator.FromTcfRecord)

<summary>
    GDPR status from the TCF record UMP writes. UMP is the one authority on applicability
    (IABTCF_gdprApplies). Only a recorded answer counts as a refusal, and it outranks a later
    "does not apply" (DR-34). The answer is Purpose 1 (store and access information on a
    device), the purpose Consent Mode grounds ad_storage on. An unreadable record, or one UMP
    has not written (no successful update yet, or no GDPR message published), is Unknown.
</summary>

## Governs: Runtime/ConsentCoordinator.cs (ConsentCoordinator.ApplyConsent)

<summary>
    Idempotent fan-out of a resolved decision to every vendor. <paramref name="initial"/>
    true on the boot path (adapters get Initialize), false on every re-resolution
    (consent flow, privacy options, app focus: UpdateConsent). Consent analytics EVENTS are deliberately NOT here: they
    stay change-gated at the call site (DR-41: markers must lead FlushPending).
</summary>

R2: guard each vendor's boot Initialize behind catch-continue so one vendor throwing
can't skip the others or the trailing diagnostics snapshot. UpdateConsent (the
re-resolution path) is left unguarded; its callers guard at their own call site.

Facebook = attribution: use advertiserTracking (ATT + ad consent, NOT ads-present),
so Prototype keeps attributing installs while Firebase ad signals stay ads-gated.

Boot analytics consent is GRANTED by default (collection on) so first_open is countable
even before UMP resolves; ad consent follows the resolved signals. See
SorollaIOSPostProcessor / GradlePropertiesFixer for the matching platform Consent Mode
defaults that govern the very first native ping.

Adjust is initialized later, inside OnMaxSdkInitialized (MAX docs: init other SDKs in
the MAX callback). Until then its impl is null so this no-ops; on a later
re-resolution it takes the resolved ad-storage decision. Gated on ad-consent, NOT ATT
(disabling on ATT-deny would break SKAdNetwork / organic install attribution). Full-only.

MAX takes the ad-storage decision as its GDPR consent flag. AppLovin records it at SDK
initialization, and the consent flow resolves before MAX starts (Palette.OnConsentGathered).

## Governs: Runtime/ConsentCoordinator.cs (ConsentCoordinator.AdPersonalizationAllowed)

On iOS, ad personalization and ad_user_data require BOTH GDPR/UMP consent AND ATT
authorization (Apple: personalized ads need ATT; ad_storage may still follow GDPR alone).
ATTBridge.GetStatus() returns Authorized off-iOS / in Editor, so this collapses to
adConsent on Android.

## Governs: Runtime/Palette.Economy.cs (EconomyVocabulary)

<summary>
    The exact strings Palette emits to GameAnalytics for economy events: the currency slot and the
    item-type slot. GameAnalytics silently drops any resource event whose currency or item type is
    absent from its own whitelists, so the editor check that compares a project's whitelists against
    what will actually be sent reads this list rather than re-deriving the naming convention.
</summary>

## Governs: Runtime/Palette.Economy.cs (Palette.Economy.Track.Sanitize)

Sanitize once. sanitizedItemId is null when the caller didn't provide one OR
when Sanitize stripped the input to empty (e.g. itemId="___"). Preserved nullable
for Firebase so it emits the granular slot only when the game actually supplied
usable content. effectiveItemId synthesizes from the category for GameAnalytics,
whose native call rejects empty strings.

## Governs: Runtime/Palette.EventValidation.cs (Palette.ValidateEvent)

Name/param sanitization rules and limits live in the shared
EventNameSanitizer (Sorolla.Palette.Adapters) so the Palette validation
gate and the adapter implementations cannot drift apart.

GA4-reserved exact names are dropped server-side by Firebase, so reject here for ALL
vendors (DR-14). eventName is already lowercased by SanitizeEventName, matching the set.

## Governs: Runtime/Palette.EventValidation.cs (Palette.ExtractDesignEventValue)

<summary>
    Value forwarded as the GameAnalytics design-event value for a custom event.
    Only the documented <c>value</c> key is read: GA design events carry a single numeric
    value, and picking "the first numeric param" made it depend on Dictionary iteration
    order, so the same event could send different values run to run (DR-15). To attach a
    GA design value, include a numeric <c>value</c> param; otherwise no value is sent (0).
</summary>

## Governs: Runtime/Palette.Level.cs (Palette.Level.MaxTrackedStartTimes)

Cap on concurrently-tracked level start times. A real game has ~1 level in flight;
this only bounds the leak from levels Started but never Completed/Failed (B-18).

## Governs: Runtime/Palette.Level.cs (Palette.Level.Start)

Bound the in-flight start-time map: a level Started but never Completed/Failed
(player quit to menu, app backgrounded) would otherwise leak its entry forever.
Past a generous cap, drop the oldest tracked start (smallest timestamp) (B-18).

Capture timestamp synchronously so duration reflects player wall-time,
not whenever the event flushes after consent resolves.

## Governs: Runtime/Palette.Level.cs (Palette.Level.Start.snapshot)

Snapshot the caller's dict on the pre-consent queued path (DR-145 residual): the
closure runs later, after consent resolves, so a caller that mutates or reuses
the same dict before the flush would otherwise rewrite the dispatched values.
Matches TrackEvent/Economy, which already snapshot at enqueue (B-13). Only the queued
path needs it - when initialized, QueueOrExecute runs synchronously (no mutate window).

## Governs: Runtime/Palette.Level.cs (Palette.Level.WarnIfNegative)

level/world == 0 are valid (0-indexed schemes). Negatives are almost always
uninitialized ints or off-by-one bugs — warn loud but ship as-is so the bad
data stays visible in dashboards instead of being merged into bucket 0.

## Governs: Runtime/Palette.Level.cs (Palette.Level.EvictOldestStartTime)

Remove the oldest in-flight start time (smallest realtime timestamp). Only called when
the tracked-start cap is exceeded, so the per-call enumeration cost is not a hot path.

## Governs: Runtime/Palette.RemoteConfig.cs (Palette.TryResolve)

Single resolution path shared by every getter (string and typed), so one logical key
can never be served by different providers depending on the type it is read as.

## Governs: Runtime/Palette.cs (Palette)

Set synchronously at the top of Initialize, before IsInitialized (which on the MAX
path only flips after the consent window). Guards against a second Initialize() in that
window re-running the boot fan-out (DR-02).

R1 (DR-129): last ATT status we fanned consent out for. Compared on app-focus so a
mid-session ATT flip (user toggled tracking in iOS Settings while backgrounded)
re-propagates to every vendor exactly once.

## Governs: Runtime/Palette.cs (Palette.TrackEvent.payload)

Only the queued path needs a defensive copy. When initialized, QueueOrExecute runs the
action synchronously so the caller has no window to mutate it. During the pre-consent
window the closure runs later; snapshot so it dispatches the call-time values
and not whatever the caller reused the dictionary for meanwhile (B-13).

## Governs: Runtime/Palette.cs (Palette.GetAdvertisingId)

Prototype mode: Adjust is not compiled in. iOS has a free Unity built-in getter
(PrototypeAdvertisingId); Android needs a JNI shim (AndroidAdvertisingId). Full mode
never reaches this branch - the Adjust path above wins.

## Governs: Runtime/Palette.cs (Palette.MaxInitWatchdogSeconds)

R2 (DR-133 residual): if MAX never fires OnSdkInitialized (silently-failing SDK), complete
init anyway after this many foreground seconds so the SDK degrades to no-ads instead of
wedging forever. It starts only once MAX starts, after the consent prompts, so it never
times a player reading them. Uses SorollaBootstrapper's realtime coroutine host.

## Governs: Runtime/Palette.cs (Palette.Initialize)

DR-02: IsInitialized stays false for the whole consent window on the MAX path
(set in OnMaxSdkInitialized), so guarding on it alone would let a second Initialize()
in that window re-run the boot fan-out. s_initStarted is set synchronously at entry so
the second call is rejected immediately.

## Governs: Runtime/Palette.cs (Palette.Initialize.Refresh)

Resolve the boot decision from the player's last recorded answer, so a returning player who
declined never starts with analytics on. A first launch has none: ads denied until the
consent flow resolves.

## Governs: Runtime/Palette.cs (Palette.OnConsentGathered)

Called by SorollaBootstrapper once Google UMP (then ATT on iOS) has finished. MAX starts only
now: AppLovin requires a publisher's own consent flow to complete before its SDK initializes,
and records its consent flag at initialization.

Catch-continue (R2): a vendor throw here must not keep MAX from starting.

## Governs: Runtime/Palette.cs (Palette.OnConsentGathered.maxInitStarted)

Catch-continue: a MAX init throw must not strand the transition to IsInitialized. On a
throw, or when MAX cannot start (e.g. missing SorollaConfig), OnMaxSdkInitialized never
fires, so complete here in a degraded no-ads state rather than wedging (B-1 / R2).

## Governs: Runtime/Palette.cs (Palette.OnConsentGathered)

Watchdog: if OnSdkInitialized never arrives (silently-failing MAX SDK), complete anyway
(R2 / DR-133 residual). Idempotent with the normal OnMaxSdkInitialized completion via the
guard in CompleteInitialization.

## Governs: Runtime/Palette.cs (Palette.SafeInit)

R2: run a vendor's init behind a catch so one vendor throwing can't strand the rest of the
fan-out or block the transition to IsInitialized (DR-38 catch-continue posture). Internal so
ConsentCoordinator's boot fan-out can guard the analytics vendors the same way.

## Governs: Runtime/Palette.cs (Palette.OnAppFocusRegained)

R1 (DR-129): re-resolve and re-fan consent when the app regains focus, so an ATT status
that changed while backgrounded (user toggled tracking in iOS Settings) reaches every vendor
mid-session. Change-gated on ATT: off-iOS AttStatus is constant so this is inert, and it
does no work unless ATT actually moved. Called by SorollaBootstrapper.OnApplicationFocus.

## Governs: Runtime/Palette.cs (Palette.OnAppFocusRegained.ResolveConsent)

Same idempotent fan-out the consent flow uses. On Prototype this re-pushes Facebook
advertiser tracking (ATT-gated, not ads-gated), the only path that grants a
Prototype build attribution when ATT is authorized after launch.

## Governs: Runtime/Palette.cs (Palette.ResolveConsent)

Re-reads the consent record and fans the decision out to every vendor. The fan-out runs on
every call (idempotent) so an ATT-only change is never missed; OnConsentStatusChanged and the
consent_changed event fire only when their value moved. Main thread only.

Change-gated: only the analytics EVENT and the ad-consent flag flip are guarded on the
ad-consent bucket actually changing. Before readiness the event queues behind the
consent_resolved marker, which leads the flush (DR-41).

The game's handler runs last, so a throw in it cannot leave Palette's own state half-updated.

## Governs: Runtime/Palette.cs (Palette.PendingQueueCap)

Threading contract (B-14): all Palette analytics/IAP entry points and these pending queues
are main-thread only. Unity game code calls them on the main thread, and MAX callbacks are
pinned to the main thread at init (B-2), so the Queue<Action> here and Level.s_startTimes
are deliberately unsynchronized. Do not call Palette.* from a background thread.

Events fired from game Awake/Start can land before consent resolves (the pre-consent
window lasts as long as the consent prompts). Queue them here and flush on IsInitialized
so adapter dispatch always runs with resolved consent.

## Governs: Runtime/Palette.cs (Palette.FlushPending.e)

Catch-continue per event: one vendor throw must not strand the rest of the queue or
(since this runs inside OnMaxSdkInitialized) skip OnInitialized / consent markers (DR-38).

## Governs: Runtime/Palette.cs (Palette.CompleteInitialization)

The ready transition shared by every init path: flip the flag, optionally run
caller-supplied work while IsInitialized is already true but before the pre-consent queue
drains (the MAX path uses this to emit consent markers - DR-41: they must lead the flush
so a BQ query on consent_resolved doesn't miss the whole flushed batch), then drain the
queue and fire OnInitialized.

Idempotent (R2): the MAX-readiness watchdog and OnMaxSdkInitialized can both reach here
in either order. Whichever completes first wins; the second no-ops, so the pending queue
is never double-flushed and OnInitialized never fires twice.

## Governs: Runtime/Palette.cs (Palette.InitializeMax)

Returns true when MAX init actually started (callbacks subscribed, readiness will be
reached in OnMaxSdkInitialized). Returns false when it could not start - the caller must
then complete initialization itself so the SDK never wedges (B-1).

## Governs: Runtime/Palette.cs (Palette.OnMaxSdkInitialized.consent)

Consent resolved before MAX started, and GA/Firebase/FB/MAX already received it
(OnConsentGathered). Only Adjust still needs init here per MAX SDK docs: "initialize
other SDKs INSIDE the MAX callback".

## Governs: Runtime/Palette.cs (Palette.OnMaxSdkInitialized.UpdateConsent)

Adjust starts enabled after InitSdk; immediately Disable if consent denied
so we don't ship attribution events for a user who opted out.

## Governs: Runtime/Palette.cs (Palette.OnMaxSdkInitialized)

IsInitialized is set inside CompleteInitialization, before beforeFlush runs, so these
TrackEvent calls dispatch synchronously (not re-queued behind the pending events) and
therefore lead the flush (DR-41).

Ship the consent decision to analytics so we can query consent-drop cohorts from our own
data. `gdpr` + `att` are the two raw user decisions; `personalized_ads` + `analytics` are
what the SDK RESOLVED them into. On iOS personalized ads require BOTH gdpr ad-consent AND
att=authorized, so gdpr=obtained + att=denied -> personalized_ads=false is a valid,
non-personalized user. Read the resolved booleans, not the raw decisions, for behavior.

source "max" = the boot consent flow; the value predates Palette running it itself
and is kept so existing queries keep matching.

## Governs: Runtime/Palette.cs (Palette.LogConsentDiagnostics)

A refused purpose is the player's own choice in the form, not an integration problem: info, not a warning.

UMP answered yet wrote nothing: an AdMob setup problem that denies ad consent to every player.

## Governs: Runtime/SorollaBootstrapper.cs (SorollaBootstrapper.OnApplicationFocus)

Returning to the foreground can mean the user changed ATT in iOS Settings while
we were backgrounded. Re-resolve consent so the new status reaches every vendor. Guarded on
IsInitialized so the pre-consent window is skipped (nothing to re-fan yet), and on the
singleton so a duplicate bootstrapper about to be destroyed never triggers it.

## Governs: Runtime/SorollaBootstrapper.cs (SorollaBootstrapper.Start)

Only the AutoInit-created instance drives initialization. A second bootstrapper
(e.g. one manually dropped into a scene) would otherwise call Palette.Initialize
and run the consent flow a second time.

## Governs: Runtime/SorollaBootstrapper.cs (SorollaBootstrapper.AutoInit.ScheduleDelegate)

Lend our coroutine host to adapters that need delayed callbacks
(e.g. MAX exponential-backoff retries). Adapter assemblies have no
MonoBehaviour of their own and would otherwise spawn parallel GOs.

## Governs: Runtime/SorollaBootstrapper.cs (SorollaBootstrapper.DelayedInvoke.WaitForSecondsRealtime)

Realtime so app-pause naturally pauses the timer (Update doesn't tick
when suspended), and Time.timeScale=0 doesn't stall ad retries.

## Governs: Runtime/SorollaBootstrapper.cs (SorollaBootstrapper.MakePersistent.Start)

At BeforeSceneLoad, scene context may not be ready on some platforms.
EnsurePersistent() in Start() will retry when the scene is valid.

## Governs: Runtime/SorollaBootstrapper.cs (SorollaBootstrapper.Initialize.Initialize)

Full: analytics start now with ads denied. Then Google UMP (consent update, then its form
where required), then ATT on iOS, and only then MAX (Palette.OnConsentGathered): AppLovin's
own consent flow stays off, so the player never sees its terms alert.

## Governs: Runtime/SorollaBootstrapper.cs (SorollaBootstrapper.Initialize.WaitForVisibleApp)

Prototype on iOS: no GDPR form and no ads. Resolve ATT BEFORE Initialize so the boot
fan-out reads the final status; analytics stay ON regardless of ATT (no ads to gate).

## Governs: Runtime/SorollaBootstrapper.cs (SorollaBootstrapper.WaitForVisibleApp)

Wait for the app to be fully visible before a consent form or the ATT request. Calling too
early (before the window scene is active) makes iOS silently drop the ATT request and
return NOT_DETERMINED without showing the dialog.

## Governs: Runtime/SorollaBootstrapper.cs (SorollaBootstrapper.RequestAttIfNotDetermined)

Native ATT dialog only (no soft prompt). Skipped once the status is determined, including
when Google UMP's IDFA explainer message already asked during the consent flow.

## Governs: Runtime/link.xml (assembly)

Diagnostics console input backend - self-registers via [RuntimeInitializeOnLoadMethod] and
is referenced by nothing, so it strips on device without this (console won't open on device).
Only exists when the Input System package is present.
