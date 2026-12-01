using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Sorolla.Palette
{
    internal static class SorollaDebugMenuEventSystemFactory
    {
        internal static Action<GameObject> InputSystemModuleFactory;

        internal static GameObject CreateIfMissing()
        {
#if UNITY_2023_1_OR_NEWER
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return null;
#else
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() != null) return null;
#endif

            var go = new GameObject("[Palette SDK Debug Menu EventSystem]");
            go.AddComponent<EventSystem>();

            bool addedInputSystemModule = false;
#if ENABLE_INPUT_SYSTEM
            if (InputSystemModuleFactory != null)
            {
                InputSystemModuleFactory(go);
                addedInputSystemModule = true;
            }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
            if (!addedInputSystemModule)
                go.AddComponent<StandaloneInputModule>();
#else
            _ = addedInputSystemModule;
#endif

            return go;
        }
    }
}
