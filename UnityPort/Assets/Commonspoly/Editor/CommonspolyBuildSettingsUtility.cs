#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;

namespace Commonspoly.Editor
{
    /// <summary>
    /// Keeps generated Commonspoly scenes registered together so running one
    /// scene generator never removes another playable scene from Build Settings.
    /// </summary>
    public static class CommonspolyBuildSettingsUtility
    {
        /// <summary>Moves the selected scene to the first startup position without dropping other scenes.</summary>
        public static void SetFirstScene(string scenePath)
        {
            AddOrEnableScene(scenePath);
            string normalizedPath = scenePath.Replace('\\', '/');
            var scenes = new List<EditorBuildSettingsScene>(
                EditorBuildSettings.scenes ?? new EditorBuildSettingsScene[0]);

            int selectedIndex = -1;
            for (int i = 0; i < scenes.Count; i++)
            {
                if (string.Equals(scenes[i].path, normalizedPath, StringComparison.Ordinal))
                {
                    selectedIndex = i;
                    break;
                }
            }

            if (selectedIndex <= 0)
                return;

            EditorBuildSettingsScene startupScene = scenes[selectedIndex];
            scenes.RemoveAt(selectedIndex);
            scenes.Insert(0, startupScene);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        public static void AddOrEnableScene(string scenePath)
        {
            if (string.IsNullOrWhiteSpace(scenePath))
                throw new ArgumentException("SCENE_PATH_REQUIRED", nameof(scenePath));

            string normalizedPath = scenePath.Replace('\\', '/');
            if (!normalizedPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("SCENE_PATH_MUST_BE_UNITY_SCENE", nameof(scenePath));

            var scenes = new List<EditorBuildSettingsScene>(
                EditorBuildSettings.scenes ?? new EditorBuildSettingsScene[0]);

            for (int i = 0; i < scenes.Count; i++)
            {
                if (!string.Equals(scenes[i].path, normalizedPath, StringComparison.Ordinal))
                    continue;

                if (!scenes[i].enabled)
                {
                    scenes[i] = new EditorBuildSettingsScene(normalizedPath, true);
                    EditorBuildSettings.scenes = scenes.ToArray();
                }
                return;
            }

            scenes.Add(new EditorBuildSettingsScene(normalizedPath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
#endif
