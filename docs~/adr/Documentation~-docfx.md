# Documentation~/docfx

Why the code is the way it is, kept word for word from the comments that said it.

## Governs: Documentation~/docfx/sdk.csproj (Compile)

Compile the public Runtime surface only. Exclude:
- folders that reference external SDKs (MAX/Firebase/Adjust)
- native plugin folders
- Diagnostics/InputSystem: a SEPARATE Unity assembly (Sorolla.Runtime.InputSystem.asmdef,
  references Unity.InputSystem, gated on ENABLE_INPUT_SYSTEM). It is never part of the
  Sorolla.Runtime assembly this shadow project mirrors, so it must not be globbed in.
ATTBridge.cs stays in because Palette.AttStatus references it; it only
uses UnityEngine (iOS-native path guarded by #if UNITY_IOS && !UNITY_EDITOR).
The Diagnostics/UITK debug-menu overlay stays IN: Palette.ShowDebugger/HideDebugger/
ToggleDebugger route to it, so it is reachable public API. It needs UnityEngine.UIElementsModule
(a Managed core module, referenced below) and UnityEngine.UI/EventSystems (uGUI, referenced below).

## Governs: Documentation~/docfx/sdk.csproj (PropertyGroup)

R3: document the public purchasing API (Palette.AttachPurchaseTracking / TrackPurchase overloads)
WITHOUT vendoring or stubbing Unity IAP. When docs are regenerated from inside a Unity project
that has com.unity.purchasing compiled (the normal embedded-package layout), reference Unity's
own compiled IAP assembly so the purchasing files compile and DocFX can extract OUR members.
The Unity IAP types are NOT emitted as doc pages: filterConfig restricts output to the
Sorolla.Palette namespace, so referencing the real DLL adds no duplicated IAP documentation.
When the DLL is absent (standalone SDK checkout / docs-check CI), the symbol stays undefined and
the purchasing files compile out exactly as before, so the docs build stays green.

uGUI (UnityEngine.UI.dll, namespace UnityEngine.EventSystems): required by the debug-menu
EventSystem factory, which Palette.ShowDebugger reaches. Unlike Unity.Purchasing this is NOT
#if-gated in the runtime, so it must ALWAYS resolve for a clean compile. It is a built-in
package (compiled per-project), NOT a Managed core module, so it is not in the base editor's
Managed/UnityEngine folder.
  - Local docs build (inside a Unity project): reference the project's compiled copy under
    Library/ScriptAssemblies.
  - CI (docs-check.yml): the workflow extracts UnityEngine.UI.dll from the game-ci image and
    drops it into the same UnityEngine folder as the other Managed DLLs, so $(UnityManaged)
    resolves it.
