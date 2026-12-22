# Runtime/Adapters

Why the code is the way it is, kept word for word from the comments that said it.

## Governs: Runtime/Adapters/Adjust/AdjustAdapterImpl.cs (AdjustAdapterImpl.Initialize.AttConsentWaitingInterval)

iOS only: delay the install event up to N seconds so ATT prompt can resolve
before the first install fires. Without this, Adjust can send install without
IDFA when the ATT dialog is still pending — degraded attribution for non-SKAN
paths. Docs: https://dev.adjust.com/en/sdk/unity/features/privacy
60s matches Adjust's own example; safe upper bound.

## Governs: Runtime/Adapters/Adjust/AdjustAdapterImpl.cs (AdjustAdapterImpl.GetAttribution)

Honor the documented contract (Palette.GetAttribution): always invoke the callback,
with null when attribution is unavailable. Dropping it pre-init hangs callers and
makes the Vitals identity rows log false timeout Warnings (DR-42/DR-64).

## Governs: Runtime/Adapters/Adjust/AdjustAdapterImpl.cs (AdjustAdapterImpl.ReportVerification)

Adjust's reports carry no code: this event is the only remote record of why a purchase was refused.

## Governs: Runtime/Adapters/Adjust/AdjustAdapterImpl.cs (AdjustAdapterImpl.VerificationOutcome)

<summary>Adjust's answer, mapped to the code the diagnostics layer keys on, so no consumer has
to classify a verification result back out of its message text. 20040 is Adjust's deterministic
"this purchase belongs to the other environment" result: the call round-tripped, the purchase
itself is not verified.</summary>

## Governs: Runtime/Adapters/Adjust/AssemblyInfo.cs (assembly)

Required for [RuntimeInitializeOnLoadMethod] to work with IL2CPP stripping

## Governs: Runtime/Adapters/AndroidAdvertisingId.cs (AndroidAdvertisingId)

<summary>
    Android advertising ID (GAID) source for Prototype mode, where Adjust (and its own
    GAID getter) is not compiled in. Unity has no built-in Android getter (dropped in 2020) -
    this is a thin JNI shim over <c>AdvertisingIdClient.getAdvertisingIdInfo</c>, which the
    Play Services dependency already vendors transitively via GA/Firebase. Must run off the
    main thread - the vendor API throws if called on it. The callback body itself only writes
    into <c>SorollaDiagnostics</c>' lock-guarded fields, so invoking it from a background
    thread is safe (DR-134 threading discipline).
</summary>

## Governs: Runtime/Adapters/AndroidAdvertisingId.cs (AndroidAdvertisingId.GetGoogleAdId)

Unity does not auto-attach raw C# threads to the JVM - AndroidJavaObject/Class
construction throws on an unattached thread. Must attach before any JNI call and
always detach before the thread exits, or repeated calls leak attached threads and
break the JVM.

## Governs: Runtime/Adapters/EventNameSanitizer.cs (EventNameSanitizer.ReservedEventNames)

GA4 reserved event names. Firebase/GA4 drop these server-side, so the shared Palette
validation gate rejects them for EVERY vendor, not just Firebase. Rejecting only on the
Firebase side let a reserved name (e.g. "error") still land in GameAnalytics while being
invisible in BigQuery, so the two vendors disagreed on what was tracked (DR-14).
Source: https://firebase.google.com/docs/reference/cpp/group/event-names

## Governs: Runtime/Adapters/FacebookAdapter.cs (FacebookAdapter.OnValidationProbe.Verdict)

Unverified absorbs what used to be two separate warnings (no app id proven, and no readable
platform list): neither proves anything about registration, and they carried the same remedy.

## Governs: Runtime/Adapters/FacebookAdapter.cs (FacebookAdapter)

Event is never used (stub for API compatibility)

## Governs: Runtime/Adapters/Firebase/FirebaseAdapterImpl.cs (FirebaseAdapterImpl.ReservedNamePrefixes)

GA4-reserved exact event NAMES are rejected upstream in the shared Palette validation gate
(EventNameSanitizer.ReservedEventNames) so every vendor agrees (DR-14). Prefixes are still
checked here as a defensive layer for the internal callers that reach FirebaseAdapter
directly, bypassing the Palette gate (e.g. MAX ad telemetry, purchase quality events).

## Governs: Runtime/Adapters/Firebase/FirebaseAdapterImpl.cs (FirebaseAdapterImpl.Initialize.available.SetAnalyticsCollectionEnabled)

Never disable collection. SetAnalyticsCollectionEnabled(false) only strips
first_open's app-instance-id (making installs uncountable) and is unreliable
on iOS — Consent Mode (SetConsent) governs identifiers instead. Force-enable
to undo any persisted disabled state from prior SDK versions (the flag
persists across launches per Firebase docs).

## Governs: Runtime/Adapters/Firebase/FirebaseAdapterImpl.cs (FirebaseAdapterImpl.TrackEvent.paramsCopy)

Defensive copy - caller may modify dict after this call

## Governs: Runtime/Adapters/Firebase/FirebaseAdapterImpl.cs (FirebaseAdapterImpl.TrackProgressionEvent.isStart)

GA4 spec: Start -> level_start, Complete -> level_end{success=1}, Fail -> level_end{success=0}.
level_fail is NOT a GA4 event - the built-in Games > Levels report only aggregates level_end.

## Governs: Runtime/Adapters/Firebase/FirebaseAdapterImpl.cs (FirebaseAdapterImpl.TrackProgressionEvent)

Merge extra params (skip collisions with base params).
Note: score is intentionally NOT attached to level_start/level_end - it's fired
separately as post_score below to match the canonical GA4 shape.

Canonical GA4 score routing: post_score is its own event with just the score.
Studios join to neighboring level_end via session_id in BigQuery if they need it.

## Governs: Runtime/Adapters/Firebase/FirebaseAdapterImpl.cs (FirebaseAdapterImpl.TrackResourceEvent.isSource)

GA4 spec: earn_virtual_currency canonical params are virtual_currency_name + value
only; spend_virtual_currency additionally supports item_name. We respect that
asymmetry instead of stuffing item_name onto earn. The EconomySource/Sink enum
(itemType) and the granular itemId go to direction-specific custom params so
analysts can segment without abusing the canonical item_name slot on earn:
  earn  -> source (=enum), source_item (=itemId, only when caller supplied one)
  spend -> item_name (=itemId, canonical), sink (=enum)

## Governs: Runtime/Adapters/Firebase/FirebaseAdapterImpl.cs (FirebaseAdapterImpl.SetUserProperty)

GA4 limits: name <= 24 chars, value <= 36 chars, name cannot start with reserved prefixes.
Names starting with ga_/google_/firebase_/_ are dropped server-side anyway - drop here too with a warning.

## Governs: Runtime/Adapters/Firebase/FirebaseAdapterImpl.cs (FirebaseAdapterImpl)

AppLovin revenuePrecision (publisher_defined | exact | estimated | undefined | "");
attach only when present so revenue can be filtered by estimate quality (DR-06).

## Governs: Runtime/Adapters/Firebase/FirebaseAdapterImpl.cs (FirebaseAdapterImpl.items)

GA4 canonical purchase shape requires items[] with item_id + price + quantity for
the Monetization > In-app purchases per-product revenue breakdown to populate.
Spec: https://developers.google.com/analytics/devguides/collection/ga4/reference/events#purchase
Without price+quantity, total revenue flows via top-level `value` but per-product
drill-down in GA4 is degraded.

## Governs: Runtime/Adapters/Firebase/FirebaseAdapterImpl.cs (FirebaseAdapterImpl.Parameter)

store_environment lets GA4/BQ filter sandbox/TestFlight revenue from client-side
purchase telemetry. It is a StoreKit JWS-sourced client label on iOS, not receipt
verification; "unknown" on Android, where client-side sandbox detection is not reliable.

## Governs: Runtime/Adapters/Firebase/FirebaseAdapterImpl.cs (FirebaseAdapterImpl.ApplyConsentSignals)

<summary>
    Sets Firebase Consent Mode v2 signals. The three axes are decoupled:
    <list type="bullet">
      <item><paramref name="analyticsConsent"/> gates analytics_storage (granted unless the
      user is a confirmed GDPR decline) so installs/first_open stay countable.</item>
      <item><paramref name="adStorageConsent"/> gates ad_storage and follows the GDPR/UMP
      decision (granted only once the CMP resolves).</item>
      <item><paramref name="adPersonalizationConsent"/> gates ad_personalization AND
      ad_user_data. On iOS this additionally requires ATT authorization: personalized ads
      need BOTH GDPR consent AND ATT, so an ATT-denied user is reported non-personalized
      (Firebase sets non_personalized_ads=1) even when GDPR consent was granted.</item>
    </list>
    All four signals are re-asserted together every call, which preserves the stored
    ad_personalization choice across an analytics/ad_storage toggle. Collection itself is
    never toggled here — see Initialize.
</summary>

## Governs: Runtime/Adapters/Firebase/FirebaseAdapterImpl.cs (FirebaseAdapterImpl.FlushPendingEvents.e)

Catch-continue per event so one vendor/SDK throw can't strand the rest of the queue (DR-38).

## Governs: Runtime/Adapters/Firebase/FirebaseAdapterImpl.cs (FirebaseAdapterImpl.QueueOrExecute)

Init completes and the queue flushes on the main thread; an early call from a vendor
thread joins it there, so it cannot land in the queue after the flush.

Firebase permanently unavailable — drop (queueing would leak). Warn once so the
loss is visible: such events still show in Sorolla Vitals (recorded before the
Firebase hand-off) but never reach Firebase, which reads as "in the game, not in
Firebase realtime". Usual root cause: missing GoogleService-Info.plist / deps.

## Governs: Runtime/Adapters/Firebase/FirebaseAdapterImpl.cs (FirebaseAdapterImpl.SanitizeEventName.i)

Firebase/GA4-specific defensive rejection for direct callers that bypass the Palette
gate: reserved prefixes are silently dropped server-side, so drop here too and warn.
(Exact reserved names are handled by the shared gate, see ReservedNamePrefixes comment.)

## Governs: Runtime/Adapters/Firebase/FirebaseCrashlyticsAdapterImpl.cs (FirebaseCrashlyticsAdapterImpl.Initialize.available.ReportUncaughtExceptionsAsFatal)

Route uncaught C# exceptions to Crashlytics as FATAL (v10.4.0+ recommended,
per https://firebase.google.com/docs/crashlytics/unity/customize-crash-reports).
Without this, uncaught exceptions are not auto-reported — only native crashes are.

## Governs: Runtime/Adapters/Firebase/FirebaseCrashlyticsAdapterImpl.cs (FirebaseCrashlyticsAdapterImpl.FlushPendingActions.e)

Catch-continue per action so one throw can't strand the rest of the queue (DR-38).

## Governs: Runtime/Adapters/Firebase/FirebaseCrashlyticsAdapterImpl.cs (FirebaseCrashlyticsAdapterImpl.OnLogMessageReceived)

LogType.Exception is handled natively via ReportUncaughtExceptionsAsFatal — don't
double-report here. Only capture Error / Assert as breadcrumbs for context.

## Governs: Runtime/Adapters/Firebase/FirebaseRemoteConfigAdapterImpl.cs (FirebaseRemoteConfigAdapterImpl.Initialize)

Merge, don't overwrite. Palette.Initialize calls this with defaults=null, which would
otherwise wipe defaults a studio set earlier via SetRemoteConfigDefaults from Awake/
OnEnable (DR-93). Only touch _pendingDefaults when the caller actually supplied some.

## Governs: Runtime/Adapters/Firebase/FirebaseRemoteConfigAdapterImpl.cs (FirebaseRemoteConfigAdapterImpl.Fetch)

A backoff retry can fire after exiting play mode in the Editor.

## Governs: Runtime/Adapters/Firebase/FirebaseRemoteConfigAdapterImpl.cs (FirebaseRemoteConfigAdapterImpl.ScheduleRetry)

Transient boot-time network failures (cellular waking up, captive wifi) previously
lost the whole session to defaults: the single auto-fetch was the only attempt.
Retry on a short backoff and on every app-foreground until one fetch lands.

## Governs: Runtime/Adapters/Firebase/FirebaseRemoteConfigAdapterImpl.cs (FirebaseRemoteConfigAdapterImpl.ActivateAsync.task)

Result is false when there was nothing new to activate - don't claim
Live freshness or raise a spurious change event for a no-op.

## Governs: Runtime/Adapters/IabTcf.cs (IabTcf)

<summary>
    The IAB TCF v2 record a CMP (Google UMP) keeps on the device. iOS CMPs and the Editor store it
    in standard user defaults, which Unity maps to PlayerPrefs. Android stores it in the default
    SharedPreferences (per the IAB spec), reachable only via JNI - Unity PlayerPrefs is a different
    file there. Main thread only (PlayerPrefs throws elsewhere).
</summary>

## Governs: Runtime/Adapters/IabTcf.cs (IabTcf.Read)

<summary>
    Returns false when the record could not be read. That is NOT "no TC string": an absent
    string is positive evidence that nobody answered the CMP, an unreadable record is not.
    <paramref name="gdprApplies"/>: 1 applies, 0 does not apply, -1 unset (the IAB spec writes
    booleans as integers on mobile). Only the TC-string PRESENCE is exposed, never the string;
    purpose bits are the consent decision a QA gate checks, not PII.
</summary>

## Governs: Runtime/Adapters/IabTcf.cs (IabTcf.ReadGdprApplies)

A CMP that stores gdprApplies with a non-integer type makes the typed read throw. That only
loses the applicability hint (-1 = unset), not the TC-string evidence read above it.

## Governs: Runtime/Adapters/MAX/MaxAdapterImpl.cs (MaxAdapterImpl)

_init only flips true after MAX finishes (OnSdkInit), so a second Initialize() in the
init window would pass an `if (_init)` guard and re-subscribe OnSdkInitializedEvent,
double-registering the ad-revenue callbacks. _initStarted is set at entry to block that (DR-02).

## Governs: Runtime/Adapters/MAX/MaxAdapterImpl.cs (MaxAdapterImpl.MaxBackoffShift)

Exponential backoff for ad load failures, per AppLovin guidance:
https://dash.applovin.com/documentation/mediation/unity/ad-formats/interstitials
Without backoff, no-fill / network failures retry-storm the waterfall and
burn battery + heat. Cap at 2^6 = 64s.

## Governs: Runtime/Adapters/MAX/MaxAdapterImpl.cs (MaxAdapterImpl.Initialize.InvokeEventsOnUnityMainThread)

Keep MAX's own per-event threading (null). A fullscreen ad pauses Unity, so MAX reports its
revenue on a background thread: it must reach Adjust and Firebase there, because an app
closed or killed during the ad never runs its main thread again. True held that revenue
until the ad closed and lost it (3.18.1-4.0.8); false would move every other ad callback
off the main thread. Palette state reached from MAX's thread hands itself to the main
thread (MainThread).

## Governs: Runtime/Adapters/MAX/MaxAdapterImpl.cs (MaxAdapterImpl.UpdateConsent)

Palette runs Google UMP itself with AppLovin's consent flow disabled, so AppLovin takes the
resolved decision from this flag (it records it at SDK initialization).

## Governs: Runtime/Adapters/MAX/MaxAdapterImpl.cs (MaxAdapterImpl.AcquireScreenWake)

Prevent device screen from dimming/sleeping while a fullscreen ad is displayed.
MAX and mediated networks don't consistently set FLAG_KEEP_SCREEN_ON on every adapter,
and some hidden/failed callbacks can be missed; focus-regain acts as a safety release.

## Governs: Runtime/Adapters/MAX/MaxAdapterImpl.cs (MaxAdapterImpl.OnSdkInit.Vital)

config is not read: its consent geography is AppLovin's, and Google UMP decides consent.

## Governs: Runtime/Adapters/MAX/MaxAdapterImpl.cs (MaxAdapterImpl.ScheduleRewardedRetry.ScheduleDelegate)

Defensive: if Bootstrapper hasn't wired the scheduler, fall back to
immediate load (matches pre-fix behavior). In practice never hits —
ScheduleDelegate is set at BeforeSceneLoad, well before MAX init.

## Governs: Runtime/Adapters/MAX/MaxAdapterImpl.cs (MaxAdapterImpl.TrackAdShowRequested)

User-intent events. Background load/retry churn is left to the MAX dashboard;
Firebase gets the two events that matter for the in-app funnel:
  ad_show_requested  — user code called ShowRewardedAd/ShowInterstitialAd
  ad_show_failed     — that call returned without showing an ad
Pair with existing ad_impression to get show-rate = impressions / requests.
Breakdown by `reason` isolates offline/no-fill (not_ready) vs display bugs
(display_error) vs init race conditions (not_initialized).

## Governs: Runtime/Adapters/MAX/MaxAdapterImpl.cs (MaxAdapterImpl.TrackAdRevenue)

MaxAdapter records the impression for the Vitals "Ad revenue" row (DR-09) and fans it out to
Adjust/Firebase through MaxAdRevenueRelay, so the MAX bridge stays MAX-only. It drops MAX's -1
"no valid revenue" first. Placement is the label MAX echoes from the show call.

## Governs: Runtime/Adapters/MainThread.cs

<summary>
    The Unity main thread, for Palette state that vendor callbacks reach from other threads. A
    fullscreen ad pauses Unity and MAX reports its revenue on a background thread: the vendor calls
    run there at once, and the Palette state they reach (diagnostics, Firebase's pre-init queue) hands
    itself to the main thread.
</summary>

## Governs: Runtime/Adapters/MaxAdRevenueRelay.cs

<summary>
    Fans MAX ad-revenue impressions out to Adjust/Firebase. Kept separate from
    MaxAdapterImpl so the MAX bridge only ever talks to the MAX SDK; this is the one place
    that decides which other vendors receive ad-revenue telemetry and in what shape.
</summary>

## Governs: Runtime/Adapters/MaxAdRevenueRelay.cs (MaxAdRevenueRelay.Register)

RuntimeInitializeOnLoadMethod runs on every Editor play session even when domain reload
is disabled; static events can survive that boundary, so de-dupe before subscribing.

## Governs: Runtime/Adapters/MaxAdapter.cs (MaxAdapter)

Coroutine scheduler injected by SorollaBootstrapper. Used by MaxAdapterImpl
for exponential-backoff retries on ad load failures (per AppLovin guidance).
Adapter assembly has no MonoBehaviour to host coroutines itself; Bootstrapper
is the SDK-wide persistent host.

## Governs: Runtime/Adapters/MaxAdapter.cs (MaxAdapter.RecordAdRevenue)

<summary>
    Fans one paid impression out to diagnostics, Adjust and Firebase, on the calling thread: MAX reports
    fullscreen revenue on a background thread while Unity is paused.
</summary>

MAX returns Revenue = -1 when the impression has no valid revenue (error or test mode,
per AppLovin docs). Forwarding it would push negative revenue into Adjust/Firebase/
downstream analytics and corrupt ROAS, so drop the fan-out and warn with the raw value.

## Governs: Runtime/Adapters/PrototypeAdvertisingId.cs (PrototypeAdvertisingId)

<summary>
    iOS advertising ID source for Prototype mode, where Adjust (and its IDFA getter) is not
    compiled in. Wraps Unity's built-in <c>Application.RequestAdvertisingIdentifierAsync</c> -
    still present in Unity 6, iOS-only (Unity dropped Android support in 2020; see
    <see cref="AndroidAdvertisingId"/> for the Android path). Full mode keeps using
    <c>AdjustAdapter.GetIdfa</c> - this type is never called when Adjust is compiled in.
</summary>

## Governs: Runtime/Adapters/RemoteConfigState.cs (RemoteConfigState)

<summary>
    Vendor-neutral Remote Config state: freshness level, registered in-app defaults,
    change subscribers, and waiters. Fed by the Firebase impl and the GameAnalytics
    adapter; read by the public Palette Remote Config surface.
    Levels mirror Sorolla.Palette.RemoteConfigStatus (0 Defaults, 1 Cached, 2 Live);
    kept as ints here because this assembly cannot reference Sorolla.Runtime.
</summary>

## Governs: Runtime/Adapters/RemoteConfigState.cs (RemoteConfigState.SubscribeChanged.SafeInvoke)

"Readable" covers the GA-before-Firebase window too: GA values can be served
while Level is still Defaults (status stays Firebase-governed by design).

## Governs: Runtime/Adapters/RemoteConfigState.cs (RemoteConfigState.SafeRaise)

One bad subscriber must not strand the others (same posture as Palette.FlushPending).

## Governs: Runtime/Adapters/UmpBridge.cs (UmpBridge.ShowPrivacyOptions.formOpen)

A second call while the form is up (a double tap) waits for that form: overwriting the one
callback slot would drop the first caller's completion when the form closes.

## Governs: Runtime/Adapters/UmpBridge.cs (UmpBridge.OnMainThread)

UMP answers on its own thread (the Android UI thread, the iOS main queue). Callers are on the
Unity main thread, so post the completion back to the context they called from.

## Governs: Runtime/Adapters/UmpBridge.cs (UmpBridge.RunOnUiThread)

UMP's forms and consent update run on the UI thread. The activity stays referenced until UMP
answers. A synchronous throw (UMP missing from the build) completes with its message.
