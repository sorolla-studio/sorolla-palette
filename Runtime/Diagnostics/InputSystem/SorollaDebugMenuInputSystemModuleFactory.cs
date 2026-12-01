using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.Scripting;

namespace Sorolla.Palette
{
    [Preserve]
    internal static class SorollaDebugMenuInputSystemModuleFactory
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        [Preserve]
        static void Register()
        {
            SorollaDebugMenuEventSystemFactory.InputSystemModuleFactory = go => go.AddComponent<InputSystemUIInputModule>();
        }
    }
}
