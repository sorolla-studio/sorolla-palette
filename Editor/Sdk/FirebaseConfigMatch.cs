using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Sorolla.Palette.Health;

namespace Sorolla.Palette.Editor
{
    internal enum FirebaseConfigMatchResult { Match, Mismatch, Unparseable }

    internal static class FirebaseConfigMatch
    {
        internal static FirebaseConfigMatchResult MatchAndroid(
            string googleServicesJson, string expectedApplicationId, out IReadOnlyCollection<string> foundPackageNames)
        {
            foundPackageNames = Array.Empty<string>();
            if (!TryParseAndroidPackageNames(googleServicesJson, out HashSet<string> names))
                return FirebaseConfigMatchResult.Unparseable;

            foundPackageNames = names;
            return names.Contains(expectedApplicationId)
                ? FirebaseConfigMatchResult.Match
                : FirebaseConfigMatchResult.Mismatch;
        }

        internal static FirebaseConfigMatchResult MatchIos(
            string plistXml, string expectedBundleId, out string foundBundleId)
        {
            foundBundleId = null;
            if (!TryParseIosBundleId(plistXml, out string bundleId))
                return FirebaseConfigMatchResult.Unparseable;

            foundBundleId = bundleId;
            return bundleId == expectedBundleId
                ? FirebaseConfigMatchResult.Match
                : FirebaseConfigMatchResult.Mismatch;
        }

        internal static bool TryParseAndroidPackageNames(string json, out HashSet<string> packageNames)
        {
            packageNames = new HashSet<string>();
            if (string.IsNullOrWhiteSpace(json))
                return false;

            if (!(MiniJson.Deserialize(StripBom(json)) is Dictionary<string, object> root) ||
                !root.TryGetValue("client", out object clientObj) ||
                !(clientObj is List<object> clients))
                return false;

            foreach (object c in clients)
            {
                if (c is Dictionary<string, object> client &&
                    client.TryGetValue("client_info", out object ciObj) && ciObj is Dictionary<string, object> ci &&
                    ci.TryGetValue("android_client_info", out object aciObj) && aciObj is Dictionary<string, object> aci &&
                    aci.TryGetValue("package_name", out object pkgObj) && pkgObj is string pkg &&
                    !string.IsNullOrWhiteSpace(pkg))
                    packageNames.Add(pkg.Trim());
            }
            return true;
        }

        internal static bool TryParseIosBundleId(string plistXml, out string bundleId)
        {
            bundleId = null;
            if (string.IsNullOrWhiteSpace(plistXml))
                return false;

            try
            {
                var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
                using var reader = XmlReader.Create(new StringReader(StripBom(plistXml)), settings);
                XElement dict = XDocument.Load(reader).Descendants("dict").FirstOrDefault();
                if (dict == null)
                    return false;

                List<XElement> elements = dict.Elements().ToList();
                for (int i = 0; i < elements.Count - 1; i++)
                {
                    if (elements[i].Name.LocalName == "key" && elements[i].Value.Trim() == "BUNDLE_ID" &&
                        elements[i + 1].Name.LocalName == "string")
                    {
                        bundleId = elements[i + 1].Value.Trim();
                        return !string.IsNullOrEmpty(bundleId);
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        static string StripBom(string s) =>
            !string.IsNullOrEmpty(s) && s[0] == '\uFEFF' ? s.Substring(1) : s;
    }
}
