using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEditor.XR.ARKit;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.iOS;
using UnityEngine.XR.Management;

namespace CreatureHunt.Editor
{
    /// <summary>Writes the Xcode project that the cloud Mac compiles. Run by tools/build-ipad.sh.</summary>
    public static class BuildIos
    {
        const string BundleId = "com.creaturehunt.app";
        const string MinimumIos = "17.0";
        const string ArKitLoader = "UnityEngine.XR.ARKit.ARKitLoader";
        const string ArKitDefine = "UNITY_XR_ARKIT_LOADER_ENABLED";
        const string ShaVariable = "CREATURE_HUNT_SHA";
        const int Arm64 = 1;

        /// <summary>The app starts in the first one.</summary>
        public static readonly string[] ScenesInBuild = { HuntSceneBuilder.ScenePath, BareSceneBuilder.ScenePath };

        public static void Export()
        {
            string sha = Environment.GetEnvironmentVariable(ShaVariable) ?? "";
            if (!Regex.IsMatch(sha, "^[0-9a-f]{7}$"))
                throw new BuildFailedException($"{ShaVariable} must be a 7-character commit ID, but it was '{sha}'.");

            Configure();
            BareSceneBuilder.Build(sha);
            HuntSceneBuilder.Build(sha);

            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../build/ios"));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = ScenesInBuild,
                locationPathName = output,
                target = BuildTarget.iOS,
                options = BuildOptions.None,
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Export {report.summary.result}, {report.summary.totalErrors} errors.");

            RequireArKitIn(output);
            RequireEngineClassesIn(output);
            FinishInfoPlist(Path.Combine(output, "Info.plist"), sha);
            Debug.Log($"Creature Hunt {sha} exported to {output}");
        }

        /// <summary>
        /// The first swipe from an edge does nothing, as it would end the hunt. At the lower edge that works only while the line
        /// there is shown.
        /// </summary>
        public static void DeferEdgeGestures()
        {
            PlayerSettings.iOS.deferSystemGesturesMode = SystemGestureDeferMode.All;
            PlayerSettings.iOS.hideHomeButton = false;
        }

        /// <summary>Puts every setting the iPad build depends on in one place, and is safe to run again.</summary>
        public static void Configure()
        {
            PlayerSettings.companyName = "Creature Hunt";
            PlayerSettings.productName = "Creature Hunt";
            PlayerSettings.bundleVersion = "0.1";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            PlayerSettings.SetArchitecture(NamedBuildTarget.iOS, Arm64);
            PlayerSettings.iOS.targetOSVersionString = MinimumIos;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPadOnly;
            PlayerSettings.iOS.cameraUsageDescription = InfoPlist.CameraReason;
            PlayerSettings.iOS.appleEnableAutomaticSigning = false;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            DeferEdgeGestures();
            RequireReportingOff();
            TurnOnArKit();
            AssetDatabase.SaveAssets();
        }

        static void RequireReportingOff()
        {
            SerializedObject settings = new(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            SerializedProperty reporting = settings.FindProperty("submitAnalytics")
                ?? throw new BuildFailedException("Unity renamed its 'submitAnalytics' setting. Check that reporting is still off.");
            if (reporting.boolValue)
                throw new BuildFailedException("Unity's hardware reporting is on. Set submitAnalytics to 0 in ProjectSettings.asset.");
        }

        static void TurnOnArKit()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget))
            {
                const string folder = "Assets/XR";
                Directory.CreateDirectory(folder);
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, $"{folder}/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            if (!perTarget.HasSettingsForBuildTarget(BuildTargetGroup.iOS))
                perTarget.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.iOS);
            if (!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.iOS))
                perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.iOS);

            XRManagerSettings manager = perTarget.ManagerSettingsForBuildTarget(BuildTargetGroup.iOS);
            if (!manager.activeLoaders.Any(loader => loader.GetType().FullName == ArKitLoader)
                && !XRPackageMetadataStore.AssignLoader(manager, ArKitLoader, BuildTargetGroup.iOS))
                throw new BuildFailedException("Could not turn on ARKit for the iPad build.");

            // Unity's AR package adds this only while the editor window is open, which is too late for a command-line export.
            List<string> defines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.iOS)
                .Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
            if (!defines.Contains(ArKitDefine))
            {
                defines.Add(ArKitDefine);
                PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.iOS, defines.ToArray());
            }

            ARKitSettings.GetOrCreateSettings().requirement = ARKitSettings.Requirement.Required;
            EditorUtility.SetDirty(perTarget);
        }

        // Unity reports success even when it leaves ARKit out. The app then installs and shows a black screen.
        static void RequireArKitIn(string output)
        {
            string libraries = Path.Combine(output, "Libraries");
            if (Directory.GetFiles(libraries, "libUnityARKit.a", SearchOption.AllDirectories).Length == 0)
                throw new BuildFailedException(
                    $"The export has no ARKit in it. Check that {ArKitDefine} is in the iOS scripting defines, then export again.");
        }

        // Unity leaves out engine classes no script names. CreatePrimitive(Sphere) needs SphereCollider, and without it
        // the creature may never appear on the iPad, though the export reports success. These are all that the code makes by itself,
        // with the names they have in the engine.
        public static readonly IReadOnlyList<string> NeededEngineClasses = new[]
        {
            "GameObject", "Transform", "UI::RectTransform", "UI::Canvas", "UI::CanvasRenderer", "Camera", "RenderTexture",
            "Mesh", "MeshFilter", "MeshRenderer", "SkinnedMeshRenderer", "SphereCollider", "Material", "Shader", "Texture2D", "Sprite",
            "TextRendering::Font", "TextRenderingPrivate::TextMesh", "AudioSource", "AudioClip", "AudioListener",
        };

        static void RequireEngineClassesIn(string output)
        {
            string[] found = Directory.GetFiles(output, "UnityClassRegistration.cpp", SearchOption.AllDirectories);
            if (found.Length == 0)
                throw new BuildFailedException("The export has no UnityClassRegistration.cpp to check.");
            string registered = File.ReadAllText(found[0]);
            List<string> missing = NeededEngineClasses.Where(name => !registered.Contains("RegisterUnityClass<" + name + ">")).ToList();
            if (missing.Count > 0)
                throw new BuildFailedException($"The export left out engine classes the app needs: {string.Join(", ", missing)}.");
        }

        static void FinishInfoPlist(string path, string sha)
        {
            var plist = new PlistDocument();
            plist.ReadFromFile(path);
            InfoPlist.Apply(plist.root, sha);
            plist.WriteToFile(path);

            var written = new PlistDocument();
            written.ReadFromFile(path);
            List<string> missing = InfoPlist.FindMissing(written.root);
            if (missing.Count > 0)
                throw new BuildFailedException($"Info.plist is missing: {string.Join(", ", missing)}");
        }
    }
}
