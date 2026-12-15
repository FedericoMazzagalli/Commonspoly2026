#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Commonspoly.Editor
{
    /// <summary>
    /// Reproducible player builds for open targets. Start each Unity process with
    /// the matching -buildTarget so target-specific compiler symbols are correct.
    /// </summary>
    public static class CommonspolyBuildCommand
    {
        private const string ProductName = "Commonspoly";

        [MenuItem("Commonspoly/Build/Windows 64-bit (Prototype)")]
        public static void BuildWindows64Prototype() { BuildFromMenu("win64", "prototype"); }

        [MenuItem("Commonspoly/Build/Linux x86_64 (Prototype)")]
        public static void BuildLinux64Prototype() { BuildFromMenu("linux64", "prototype"); }

        [MenuItem("Commonspoly/Build/WebGL (Prototype)")]
        public static void BuildWebGlPrototype() { BuildFromMenu("webgl", "prototype"); }

        [MenuItem("Commonspoly/Build/Android ARM64 (Prototype)")]
        public static void BuildAndroidPrototype() { BuildFromMenu("android", "prototype"); }

        /// <summary>
        /// Batch entry point. Arguments: -commonspolyTarget win64|linux64|webgl|android,
        /// -commonspolyScene prototype|online, and optional -commonspolyOutput path.
        /// </summary>
        public static void BuildFromCommandLine()
        {
            int exitCode = 1;
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                string targetName = GetArgument(args, "-commonspolyTarget");
                string sceneProfile = GetArgument(args, "-commonspolyScene");
                string outputPath = GetArgument(args, "-commonspolyOutput");
                if (string.IsNullOrWhiteSpace(targetName))
                    throw new InvalidOperationException("COMMONSPOLY_BUILD_TARGET_REQUIRED");
                if (string.IsNullOrWhiteSpace(sceneProfile)) sceneProfile = "prototype";
                Build(targetName, sceneProfile, outputPath);
                exitCode = 0;
            }
            catch (Exception exception) { Debug.LogException(exception); }
            EditorApplication.Exit(exitCode);
        }

        public static bool TryResolveTarget(string targetName, out BuildTarget target,
            out BuildTargetGroup targetGroup, out string requiredExtension)
        {
            target = BuildTarget.NoTarget;
            targetGroup = BuildTargetGroup.Unknown;
            requiredExtension = string.Empty;
            switch ((targetName ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "win64":
                    target = BuildTarget.StandaloneWindows64;
                    targetGroup = BuildTargetGroup.Standalone;
                    requiredExtension = ".exe";
                    return true;
                case "linux64":
                    target = BuildTarget.StandaloneLinux64;
                    targetGroup = BuildTargetGroup.Standalone;
                    requiredExtension = ".x86_64";
                    return true;
                case "webgl":
                    target = BuildTarget.WebGL;
                    targetGroup = BuildTargetGroup.WebGL;
                    return true;
                case "android":
                    target = BuildTarget.Android;
                    targetGroup = BuildTargetGroup.Android;
                    requiredExtension = ".apk";
                    return true;
                default: return false;
            }
        }

        public static string DefaultOutputPath(string targetName)
        {
            BuildTarget target; BuildTargetGroup group; string extension;
            if (!TryResolveTarget(targetName, out target, out group, out extension))
                throw new ArgumentException("UNSUPPORTED_COMMONSPOLY_BUILD_TARGET", nameof(targetName));
            switch (target)
            {
                case BuildTarget.StandaloneWindows64: return "Builds/Windows64/" + ProductName + extension;
                case BuildTarget.StandaloneLinux64: return "Builds/Linux64/" + ProductName + extension;
                case BuildTarget.WebGL: return "Builds/WebGL";
                case BuildTarget.Android: return "Builds/Android/" + ProductName + extension;
                default: throw new ArgumentOutOfRangeException(nameof(targetName));
            }
        }

        public static string ScenePathFor(string sceneProfile)
        {
            switch ((sceneProfile ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "menu": return "Assets/Scenes/CommonspolyMainMenu.unity";
                case "prototype": return "Assets/Scenes/CommonspolyPrototype.unity";
                case "online": return "Assets/Scenes/CommonspolyOnline.unity";
                default: return null;
            }
        }

        /// <summary>
        /// The menu build includes every scene it can navigate to. Direct scene
        /// profiles remain useful for testing a specific scene in isolation.
        /// </summary>
        public static string[] BuildScenePathsFor(string sceneProfile)
        {
            if (string.Equals(sceneProfile, "menu", StringComparison.OrdinalIgnoreCase))
                return new[]
                {
                    ScenePathFor("menu"),
                    ScenePathFor("prototype"),
                    ScenePathFor("online")
                };

            string path = ScenePathFor(sceneProfile);
            return path == null ? new string[0] : new[] { path };
        }

        private static string SceneProfileForPath(string scenePath)
        {
            if (scenePath == ScenePathFor("menu")) return "menu";
            if (scenePath == ScenePathFor("prototype")) return "prototype";
            if (scenePath == ScenePathFor("online")) return "online";
            return null;
        }

        private static void BuildFromMenu(string targetName, string sceneProfile)
        {
            try { Build(targetName, sceneProfile, null); }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Commonspoly Build", exception.Message, "Aceptar");
            }
        }

        private static void Build(string targetName, string sceneProfile, string requestedOutputPath)
        {
            BuildTarget target; BuildTargetGroup targetGroup; string extension;
            if (!TryResolveTarget(targetName, out target, out targetGroup, out extension))
                throw new InvalidOperationException("UNSUPPORTED_COMMONSPOLY_BUILD_TARGET: " + targetName);
            if (!BuildPipeline.IsBuildTargetSupported(targetGroup, target))
                throw new InvalidOperationException("BUILD_MODULE_NOT_INSTALLED: install Unity Build Support for " + targetName + ".");
            if (EditorUserBuildSettings.activeBuildTarget != target)
                throw new InvalidOperationException(
                    "ACTIVE_BUILD_TARGET_MISMATCH: restart Unity with -buildTarget " + targetName +
                    " before invoking this build. Target compiler symbols are fixed when the Editor session starts.");

            string[] buildScenePaths = BuildScenePathsFor(sceneProfile);
            if (buildScenePaths.Length == 0)
                throw new InvalidOperationException("UNKNOWN_COMMONSPOLY_SCENE_PROFILE: " + sceneProfile);

            for (int i = 0; i < buildScenePaths.Length; i++)
            {
                string dependencyProfile = SceneProfileForPath(buildScenePaths[i]);
                EnsureSceneExists(dependencyProfile, buildScenePaths[i]);
            }

            if (string.Equals(sceneProfile, "online", StringComparison.OrdinalIgnoreCase))
            {
#if !COMMONSPOLY_FIREBASE_UNITY
                throw new InvalidOperationException(
                    "ONLINE_BUILD_REQUIRES_FIREBASE: import Firebase App/Auth/Firestore, configure the project, " +
                    "define COMMONSPOLY_FIREBASE_UNITY, then reopen Unity.");
#endif
            }

            ConfigureTarget(target, targetGroup);
            string outputPath = string.IsNullOrWhiteSpace(requestedOutputPath)
                ? DefaultOutputPath(targetName) : requestedOutputPath.Trim();
            outputPath = NormalizeOutputPath(outputPath, extension, target == BuildTarget.WebGL);
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string absoluteOutputPath = Path.IsPathRooted(outputPath) ? outputPath : Path.Combine(projectRoot, outputPath);
            string outputDirectory = target == BuildTarget.WebGL ? absoluteOutputPath : Path.GetDirectoryName(absoluteOutputPath);
            if (string.IsNullOrWhiteSpace(outputDirectory)) throw new InvalidOperationException("INVALID_COMMONSPOLY_BUILD_OUTPUT_PATH");
            Directory.CreateDirectory(outputDirectory);

            var options = new BuildPlayerOptions
            {
                scenes = buildScenePaths,
                locationPathName = absoluteOutputPath,
                target = target,
                targetGroup = targetGroup,
                options = BuildOptions.StrictMode
            };
            Debug.Log("COMMONSPOLY_BUILD_START target=" + targetName + " scene=" + sceneProfile + " output=" + absoluteOutputPath);
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report == null) throw new InvalidOperationException("COMMONSPOLY_BUILD_REPORT_MISSING");
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException(
                    "COMMONSPOLY_BUILD_FAILED result=" + summary.result + " errors=" + summary.totalErrors +
                    " warnings=" + summary.totalWarnings + "\n" + report.SummarizeErrors());
            Debug.Log("COMMONSPOLY_BUILD_SUCCEEDED output=" + summary.outputPath +
                " bytes=" + summary.totalSize + " warnings=" + summary.totalWarnings);
        }

        private static void EnsureSceneExists(string sceneProfile, string scenePath)
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            string absoluteScenePath = Path.Combine(root, scenePath);
            if (!File.Exists(absoluteScenePath))
            {
                if (string.Equals(sceneProfile, "menu", StringComparison.OrdinalIgnoreCase))
                    CreateCommonspolyMainMenuScene.CreateScene(false);
                else if (string.Equals(sceneProfile, "online", StringComparison.OrdinalIgnoreCase))
                    CreateCommonspolyOnlineScene.CreateScene(false);
                else CreateCommonspolyPrototypeScene.CreateScene(false);
            }
            if (!File.Exists(absoluteScenePath))
                throw new FileNotFoundException("COMMONSPOLY_SCENE_GENERATION_FAILED: " + scenePath);
            CommonspolyBuildSettingsUtility.AddOrEnableScene(scenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void ConfigureTarget(BuildTarget target, BuildTargetGroup targetGroup)
        {
            NamedBuildTarget namedTarget = NamedBuildTarget.FromBuildTargetGroup(targetGroup);
            PlayerSettings.SetScriptingBackend(namedTarget, ScriptingImplementation.IL2CPP);
            if (target == BuildTarget.Android)
            {
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
                PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
                EditorUserBuildSettings.buildAppBundle = false;
            }
            else if (target == BuildTarget.WebGL)
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
                PlayerSettings.WebGL.decompressionFallback = true;
            }
        }

        private static string NormalizeOutputPath(string outputPath, string requiredExtension, bool isDirectoryOutput)
        {
            if (string.IsNullOrWhiteSpace(outputPath)) throw new ArgumentException("COMMONSPOLY_BUILD_OUTPUT_REQUIRED", nameof(outputPath));
            string normalized = outputPath.Trim();
            if (isDirectoryOutput)
            {
                if (Path.HasExtension(normalized)) throw new ArgumentException("WEBGL_OUTPUT_MUST_BE_A_DIRECTORY", nameof(outputPath));
                return normalized;
            }
            string extension = Path.GetExtension(normalized);
            if (string.IsNullOrEmpty(extension)) return normalized + requiredExtension;
            if (!string.Equals(extension, requiredExtension, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("OUTPUT_EXTENSION_MUST_BE_" + requiredExtension, nameof(outputPath));
            return normalized;
        }

        private static string GetArgument(string[] args, string name)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }
    }
}
#endif