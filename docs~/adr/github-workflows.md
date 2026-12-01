# .github/workflows

Why the code is the way it is, kept word for word from the comments that said it.

## Governs: .github/workflows/docs-check.yml (if:)

Forks can't use the Unity license secret. Skip on forked PRs; the
maintainer still gets the check on their own push and on merge.

## Governs: .github/workflows/docs-check.yml (-)

game-ci's Unity Docker images contain the reference DLLs the shadow csproj needs.
We don't run Unity - just grab the DLLs out of the image and point UNITY_PATH at them.
  - Managed/UnityEngine/*.dll  : core engine + module DLLs (incl. UnityEngine.UIElementsModule,
    which the UI Toolkit debug-menu overlay reached via Palette.ShowDebugger needs).
  - UnityEngine.UI.dll (uGUI)  : NOT a Managed core module; it is a built-in package compiled
    per-project. The debug-menu EventSystem factory (also reachable via Palette.ShowDebugger)
    needs UnityEngine.EventSystems, which lives in it. The editor ships a precompiled copy
    under ProjectTemplates; we locate it with `find` (the path carries a template version) and
    drop it into the Managed/UnityEngine folder so $(UnityManaged) resolves it. If it cannot be
    found the step FAILS LOUD rather than silently producing a zero-API extraction.

Zero-API guard: build-docs.sh already aborts if DocFX emits none of the allowlisted per-type
markdown files, but assert the public types are present in the concatenated output too, so a
partial/empty extraction can never masquerade as a passing regen. Runs on the freshly
regenerated file, so it tests EXTRACTION, not just the committed artifact.

## Governs: .github/workflows/docs-deploy.yml (UGUI_IN_IMAGE)

uGUI (UnityEngine.EventSystems) is a built-in package, not a Managed core module:
locate the editor's precompiled copy and place it beside the Managed DLLs, same as
docs-check.yml. Fail loud if absent.
