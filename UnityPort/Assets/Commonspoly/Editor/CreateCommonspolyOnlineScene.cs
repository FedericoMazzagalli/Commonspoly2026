#if UNITY_EDITOR
using System.Collections.Generic;
using Commonspoly.Presentation;
using Commonspoly.Presentation.Board;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Commonspoly.Editor
{
    /// <summary>
    /// Creates a separate online scene with independent gameplay and lobby
    /// UIDocuments so the lobby can be hidden while the 3D board remains visible.
    /// </summary>
    public static class CreateCommonspolyOnlineScene
    {
        private const string ScenePath = "Assets/Scenes/CommonspolyOnline.unity";
        private const string PanelSettingsPath = "Assets/Commonspoly/Settings/CommonspolyOnlinePanelSettings.asset";

        [MenuItem("Commonspoly/Online/Create Online Lobby Scene")]
        public static void CreateScene()
        {
            EnsureFolders();
            PanelSettings panelSettings = GetOrCreatePanelSettings();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var gameRoot = new GameObject("CommonspolyGameplay");
            gameRoot.AddComponent<CommonspolyBoardView3D>();
            var gameDocument = gameRoot.AddComponent<UIDocument>();
            gameDocument.enabled = false;
            gameDocument.panelSettings = panelSettings;
            gameDocument.sortingOrder = 0;
            gameDocument.enabled = true;
            gameRoot.AddComponent<CommonspolyGameSession>();

            var lobbyRoot = new GameObject("CommonspolyOnlineLobby");
            var lobbyDocument = lobbyRoot.AddComponent<UIDocument>();
            lobbyDocument.enabled = false;
            lobbyDocument.panelSettings = panelSettings;
            lobbyDocument.sortingOrder = 30;
            lobbyDocument.enabled = true;
            lobbyRoot.AddComponent<CommonspolyOnlineLobbyView>();
            System.Type firebaseBootstrapType = System.Type.GetType(
                "Commonspoly.Platforms.Firebase.FirebaseOnlineLobbyBootstrap, Commonspoly.Platforms.Firebase");
            if (firebaseBootstrapType != null)
                lobbyRoot.AddComponent(firebaseBootstrapType);
            else
                Debug.LogWarning(
                    "Firebase bootstrap assembly is unavailable. Import Firebase Unity SDK and define " +
                    "COMMONSPOLY_FIREBASE_UNITY before regenerating this scene.");

            CreateCameraAndLighting();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            Selection.activeGameObject = lobbyRoot;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string firebaseMessage = firebaseBootstrapType != null
                ? "Firebase bootstrap included. Configure Firebase App/Auth/Firestore and verified email accounts."
                : "Firebase bootstrap was not included. Install Firebase Unity SDK and define COMMONSPOLY_FIREBASE_UNITY to enable it.";

            EditorUtility.DisplayDialog(
                "Commonspoly Online",
                "Se creó Assets/Scenes/CommonspolyOnline.unity con el tablero 3D y un vestíbulo independiente.\n\n" +
                firebaseMessage + "\n\n" +
                "La conexión real requiere el proyecto Firebase y sus reglas configuradas.",
                "Aceptar");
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
                settings.name = "CommonspolyOnlinePanelSettings";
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

        private static void CreateCameraAndLighting()
        {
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

            var keyObject = new GameObject("Key Light");
            var key = keyObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.15f;
            key.shadows = LightShadows.Soft;
            keyObject.transform.rotation = Quaternion.Euler(48f, -28f, 0f);

            var fillObject = new GameObject("Fill Light");
            var fill = fillObject.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.35f;
            fill.shadows = LightShadows.None;
            fillObject.transform.rotation = Quaternion.Euler(32f, 145f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.30f, 0.33f, 0.36f);
        }

        private static void AddSceneToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool exists = false;
            for (int i = 0; i < scenes.Count; i++)
                if (scenes[i].path == path) exists = true;
            if (!exists)
                scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
#endif
