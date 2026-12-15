#if UNITY_EDITOR
using Commonspoly.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Commonspoly.Editor
{
    /// <summary>Creates the main menu scene used as the player entry point.</summary>
    public static class CreateCommonspolyMainMenuScene
    {
        private const string ScenePath = CommonspolyMainMenuView.MainMenuScenePath;
        private const string PanelSettingsPath =
            "Assets/Commonspoly/Settings/CommonspolyMainMenuPanelSettings.asset";

        [MenuItem("Commonspoly/Main Menu/Create Main Menu Scene")]
        public static void CreateScene() { CreateScene(true); }

        public static void CreateScene(bool showDialog)
        {
            EnsureFolders();
            // Generate destinations first so Play in the Editor can navigate
            // from the main menu without requiring a separate setup step.
            CreateCommonspolyPrototypeScene.CreateScene(false);
            CreateCommonspolyOnlineScene.CreateScene(false);
            PanelSettings settings = GetOrCreatePanelSettings();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var menuRoot = new GameObject("CommonspolyMainMenu");
            var document = menuRoot.AddComponent<UIDocument>();
            document.enabled = false;
            document.panelSettings = settings;
            document.sortingOrder = 20;
            document.enabled = true;
            menuRoot.AddComponent<CommonspolyMainMenuView>();

            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.035f, 0.055f, 0.065f);
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 20f;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);

            EditorSceneManager.SaveScene(scene, ScenePath);
            CommonspolyBuildSettingsUtility.SetFirstScene(ScenePath);
            Selection.activeGameObject = menuRoot;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Commonspoly",
                    "Se creó Assets/Scenes/CommonspolyMainMenu.unity. Desde esta pantalla se puede iniciar una partida solo o local.",
                    "Aceptar");
            }
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!AssetDatabase.IsValidFolder("Assets/Commonspoly/Settings"))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Commonspoly"))
                    AssetDatabase.CreateFolder("Assets", "Commonspoly");
                AssetDatabase.CreateFolder("Assets/Commonspoly", "Settings");
            }
        }

        private static PanelSettings GetOrCreatePanelSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                settings.name = "CommonspolyMainMenuPanelSettings";
                AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            }
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2(1920f, 1080f);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 0.5f;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            return settings;
        }
    }
}
#endif
