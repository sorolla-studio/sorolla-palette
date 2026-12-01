# Health

Why the code is the way it is, kept word for word from the comments that said it.

## Governs: Health/CapabilityPolicy.cs (CapabilityPolicy.RuleFor)

<summary>
    The ONE module → rule table. The editor gate catalog and the runtime capability accessors both
    read it, so a vendor cannot be "required in Full" on one surface and optional on the other.
    Unknown modules throw rather than defaulting: a new module must declare its rule here once.
</summary>

## Governs: Health/FacebookPlatformRegistration.cs (FacebookRegistrationVerdict)

<summary>
    What a Graph response proves about one platform's registration.
    Three verdicts, not four: no consumer distinguishes "the app has zero platforms" from "this
    platform is missing" - both mean every native call from this build gets rejected, and both
    carry the same remedy.
</summary>

## Governs: Health/FacebookPlatformRegistration.cs (FacebookPlatformRegistration)

<summary>
    The SOLE owner of "does this Graph response prove the current platform is registered on this
    FB app". The Editor validator and the runtime adapter both grade the same response, and before
    4.0.3 they carried divergent copies of this logic: the 4.0.1 trust patch taught the Editor that
    an absent supported_platforms field means zero platforms, but the runtime copy still read it as
    "unreadable" and graded yellow where the Editor graded red. One owner, one answer.

    Semantics (the post-4.0.1 Editor rules, now applied to both sides):
    - Graph omits supported_platforms entirely rather than returning an empty list, so field
      ABSENCE means zero platforms registered - but only once the body is proven to be THIS app's
      object. That id-proof precondition lives inside this classifier rather than in a separate
      pre-gate each caller had to remember. Without it, a 200-wrapped {"error":{...}}, a
      captive-portal {"status":"ok"}, or a permission-stripped response would grade as "no platform
      registered" and condemn an app on a fact never observed.
    - A supported_platforms value that is not a list, and any body that does not parse, are
      Unverified.

    Graph vocabulary trap: supported_platforms uses IPHONE / IPAD / ANDROID. There is no "IOS"
    value - a correctly-provisioned iOS app registers as IPHONE and/or IPAD. This shipped once as a
    false "platform missing" report. This class is the only place that vocabulary exists; callers
    pass a <see cref="FacebookPlatform"/> and keep their own human-facing display names.
</summary>

## Governs: Health/FacebookPlatformRegistration.cs (FacebookPlatformRegistration.TryGetGraphErrorMessage)

<summary>
    The Graph error message, when the body carries one. Shared because both surfaces split the
    same three credential failures out of the errorCode 190 umbrella - only the remedy wording
    differs (an asset-file fix in the Editor, a Meta-dashboard fix on device), so that stays
    with each caller.
</summary>

## Governs: Health/MiniJson.cs (MiniJson)

<summary>
Minimal JSON serializer/deserializer. Lives in Sorolla.Health because it is the only assembly
both the Editor and the runtime adapters can reach, and it is engine-free: JsonUtility cannot be
used here, and it cannot distinguish an absent field from an unparseable body anyway, which is
exactly the distinction <see cref="FacebookPlatformRegistration"/> is built on.
</summary>

## Governs: Health/MiniJson.cs (MiniJson.Parser.Parse.null)

A body that ends inside an unterminated structure is NOT valid JSON, and returning the
partial table let callers read "this field is absent" out of "these bytes never
arrived". Those are different facts: the Facebook classifier treats an absent
supported_platforms field on an id-proven body as proof of zero registered platforms
and grades it red, so a truncated response used to produce a confident red verdict on
evidence that was merely cut short. Truncation now reports as unparseable, which every
caller already handles.

## Governs: Health/MiniJson.cs (MiniJson.Parser.ParseValue.ParseObject)

EOF inside an object = truncated/malformed JSON. Stop instead of spinning forever:
PeekChar() returns (char)-1 at EOF, which never equals '}' or ',', so without this
guard the loop re-parses "" keys endlessly at 100% CPU (a truncated
google-services.json would hang the editor - surfaced by the Firebase config check).
The flag is what turns the partial result into a parse failure at the top level;
returning here still provides the anti-hang guarantee.

## Governs: Health/MiniJson.cs (MiniJson.Parser.ParseArray)

EOF inside an array = truncated/malformed JSON - stop rather than spinning on
(char)-1, which never equals ']' or ',' (same infinite-loop class as ParseObject).
