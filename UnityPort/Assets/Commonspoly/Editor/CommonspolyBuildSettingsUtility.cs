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
