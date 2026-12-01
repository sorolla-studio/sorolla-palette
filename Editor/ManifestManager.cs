using System;
using System.Collections.Generic;
using System.IO;
using Sorolla.Palette.Health;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    public static class ManifestManager
    {
        private static string ManifestPath => Path.Combine(Application.dataPath, "..", "Packages", "manifest.json");

        public static bool ModifyManifest(Func<Dictionary<string, object>, List<object>, bool> modifier)
        {
            if (!File.Exists(ManifestPath))
            {
                Debug.LogError("[ManifestManager] manifest.json not found!");
                return false;
            }

            try
            {
                var jsonContent = File.ReadAllText(ManifestPath);
                var manifest = MiniJson.Deserialize(jsonContent) as Dictionary<string, object>;

                if (manifest == null)
                {
                    Debug.LogError("[ManifestManager] Failed to parse manifest.json");
                    return false;
                }

                if (!manifest.ContainsKey("scopedRegistries"))
                    manifest["scopedRegistries"] = new List<object>();

                var scopedRegistries = manifest["scopedRegistries"] as List<object>;

                if (modifier(manifest, scopedRegistries))
                {
                    var updatedJson = MiniJson.Serialize(manifest, true);
                    File.WriteAllText(ManifestPath, updatedJson);
#if UNITY_EDITOR
                    Client.Resolve();
#endif
                    return true;
                }

                return false;
            }
            catch (Exception e)
            {
                Debug.LogError($"[ManifestManager] Error modifying manifest.json: {e.Message}");
                return false;
            }
        }

        public static List<string> AddDependencies(Dictionary<string, string> packagesToAdd)
        {
            var added = new List<string>();

            ModifyManifest((manifest, scopedRegistries) =>
            {
                if (!manifest.ContainsKey("dependencies"))
                    manifest["dependencies"] = new Dictionary<string, object>();

                var dependencies = manifest["dependencies"] as Dictionary<string, object>;

                foreach (var package in packagesToAdd)
                    if (!dependencies.ContainsKey(package.Key))
                    {
                        dependencies[package.Key] = package.Value;
                        added.Add(package.Key);
                        Debug.Log($"[ManifestManager] Added {package.Key} dependency");
                    }

                return added.Count > 0;
            });

            return added;
        }

        public static bool RemoveDependencies(IEnumerable<string> packageNames)
        {
            return ModifyManifest((manifest, scopedRegistries) =>
            {
                if (!manifest.TryGetValue("dependencies", out var value))
                    return false;

                var dependencies = value as Dictionary<string, object>;
                var modified = false;

                foreach (var name in packageNames)
                    if (dependencies.Remove(name))
                    {
                        modified = true;
                        Debug.Log($"[ManifestManager] Removed {name} dependency");
                    }

                return modified;
            });
        }

        internal static bool AddOrUpdateRegistryInternal(List<object> scopedRegistries, string name, string url,
            string[] requiredScopes)
        {
            Dictionary<string, object> registry = null;
            var exists = false;

            foreach (var reg in scopedRegistries)
            {
                if (reg is Dictionary<string, object> r && r.ContainsKey("url") && r["url"].ToString() == url)
                {
                    registry = r;
                    exists = true;
                    break;
                }
            }

            if (!exists)
            {
                registry = new Dictionary<string, object>
                {
                    { "name", name },
                    { "url", url },
                    { "scopes", new List<object>(requiredScopes) }
                };
                scopedRegistries.Add(registry);
                return true;
            }

            if (!registry.TryGetValue("scopes", out object value) || !(value is List<object> scopes))
            {
                registry["scopes"] = new List<object>(requiredScopes);
                return requiredScopes.Length > 0;
            }

            bool modified = false;
            foreach (string scope in requiredScopes)
                if (!scopes.Contains(scope))
                {
                    scopes.Add(scope);
                    modified = true;
                }

            return modified;
        }

        internal static bool RemoveScopeFromRegistryInternal(
            List<object> scopedRegistries,
            string registryUrl,
            string scopeToRemove)
        {
            bool modified = false;
            foreach (object reg in scopedRegistries)
            {
                if (reg is Dictionary<string, object> registry &&
                    registry.TryGetValue("url", out object url) && url?.ToString() == registryUrl &&
                    registry.TryGetValue("scopes", out object value) && value is List<object> scopes)
                    while (scopes.Remove(scopeToRemove))
                        modified = true;
            }

            return modified;
        }
    }
}
