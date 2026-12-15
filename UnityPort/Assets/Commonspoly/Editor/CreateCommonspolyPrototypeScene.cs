#if UNITY_EDITOR
using Commonspoly.Presentation;
using Commonspoly.Presentation.Board;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Commonspoly.Editor
{
    public static class CreateCommonspolyPrototypeScene
    {
        private const string ScenePath = "Assets/Scenes/CommonspolyPrototype.unity";
        private const string PanelSettingsPath = "Assets/Commonspoly/Settings/CommonspolyPanelSettings.asset";

        private static PanelSettings GetOrCreatePanelSettings()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Commonspoly/Settings"))
                AssetDatabase.CreateFolder("Assets/Commonspoly", "Settings");

            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                settings.name = "CommonspolyPanelSettings";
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

        [MenuItem("Commonspoly/Prototype/Create 3D Board Scene")]
        public static void CreateScene()
        {
            CreateScene(true);
        }

        /// <summary>Creates the scene without a modal dialog when called from batch builds.</summary>
        public static void CreateScene(bool showDialog)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Commonspoly");
            root.AddComponent<CommonspolyBoardView3D>();
            var uiDocument = root.AddComponent<UIDocument>();
            uiDocument.enabled = false;
            uiDocument.panelSettings = GetOrCreatePanelSettings();
            uiDocument.sortingOrder = 20f;
            uiDocument.enabled = true;
            root.AddComponent<CommonspolyGameSession>();

            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 15.5f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 120f;
            cameraObject.transform.position = new Vector3(0f, 26f, -24f);
            cameraObject.transform.rotation = Quaternion.Euler(48f, 0f, 0f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.055f, 0.075f, 0.085f);
            camera.allowHDR = false;
            camera.allowMSAA = true;
            cameraObject.AddComponent<CommonspolyCameraController>();

            var lightObject = new GameObject("Key Light");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(48f, -28f, 0f);

            var fillObject = new GameObject("Fill Light");
            var fill = fillObject.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.35f;
            fill.shadows = LightShadows.None;
            fillObject.transform.rotation = Quaternion.Euler(32f, 145f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.30f, 0.33f, 0.36f);

            EditorSceneManager.SaveScene(scene, ScenePath);
            CommonspolyBuildSettingsUtility.AddOrEnableScene(ScenePath);
            Selection.activeGameObject = root;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Commonspoly",
                    "Se creó Assets/Scenes/CommonspolyPrototype.unity. Abre la escena y pulsa Play para generar el tablero 3D.",
                    "Aceptar");
            }
        }
    }
}
#endif
