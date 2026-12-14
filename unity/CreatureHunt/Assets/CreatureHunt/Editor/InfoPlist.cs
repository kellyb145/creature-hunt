using System.Collections.Generic;
using System.Linq;
using UnityEditor.iOS.Xcode;

namespace CreatureHunt.Editor
{
    /// <summary>The texts and services iPadOS needs before it allows the camera and the link to the other iPad.</summary>
    public static class InfoPlist
    {
        const string BuildShaKey = "BuildSha";
        const string BonjourKey = "NSBonjourServices";

        static readonly Dictionary<string, string> Texts = new()
        {
            ["NSCameraUsageDescription"] = "Creature Hunt uses the camera to show creatures in your room.",
            ["NSLocalNetworkUsageDescription"] = "Creature Hunt connects to the other iPad so you can play together.",
        };

        static readonly string[] BonjourServices = { "_creature-hunt._tcp", "_creature-hunt._udp" };

        public static string CameraReason => Texts["NSCameraUsageDescription"];

        public static void Apply(PlistElementDict root, string buildSha)
        {
            foreach (KeyValuePair<string, string> text in Texts)
                root.SetString(text.Key, text.Value);

            PlistElementArray services = root.CreateArray(BonjourKey);
            foreach (string service in BonjourServices)
                services.AddString(service);

            root.SetString(BuildShaKey, buildSha);
        }

        /// <summary>Names every needed key that is absent or blank. Empty means the app is ready to build.</summary>
        public static List<string> FindMissing(PlistElementDict root)
        {
            List<string> missing = Texts.Keys.Where(key => IsBlank(root, key)).ToList();

            bool hasServices = root.values.TryGetValue(BonjourKey, out PlistElement element)
                && element is PlistElementArray services
                && BonjourServices.All(needed => services.values.Any(s => s is PlistElementString text && text.value == needed));
            if (!hasServices)
                missing.Add(BonjourKey);

            if (IsBlank(root, BuildShaKey))
                missing.Add(BuildShaKey);
            return missing;
        }

        static bool IsBlank(PlistElementDict root, string key) =>
            !root.values.TryGetValue(key, out PlistElement element)
            || element is not PlistElementString text
            || string.IsNullOrWhiteSpace(text.value);
    }
}
