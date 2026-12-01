using System;
using System.Linq;

namespace Sorolla.Palette.Editor
{
    public static class SdkDetector
    {
        public static bool IsInstalled(SdkId id)
        {
            if (!SdkRegistry.All.TryGetValue(id, out var info))
                return false;

            return CheckTypes(info.DetectionTypes) || CheckAssemblies(info.DetectionAssemblies);
        }

        public static bool IsInstalled(SdkInfo info)
        {
            return CheckTypes(info.DetectionTypes) || CheckAssemblies(info.DetectionAssemblies);
        }

        public static bool AreAllRequiredInstalled(bool isPrototype)
        {
            foreach (var sdk in SdkRegistry.GetRequired(isPrototype))
                if (!IsInstalled(sdk))
                    return false;
            return true;
        }

        private static bool CheckTypes(string[] typeNames)
        {
            return typeNames != null && typeNames.Any(t => Type.GetType(t) != null);
        }

        private static bool CheckAssemblies(string[] assemblyNames)
        {
            if (assemblyNames == null || assemblyNames.Length == 0)
                return false;

            var loaded = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var name in assemblyNames)
            {
                var term = name.ToLowerInvariant();
                if (loaded.Any(a => a.GetName().Name.ToLowerInvariant().Contains(term)))
                    return true;
            }
            return false;
        }
    }
}
