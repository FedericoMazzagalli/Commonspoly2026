#if UNITY_EDITOR
using Commonspoly.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyBuildSettingsUtilityTests
    {
        private EditorBuildSettingsScene[] _originalScenes;

        [SetUp]
        public void SetUp()
        {
            _originalScenes = EditorBuildSettings.scenes;
        }

        [TearDown]
        public void TearDown()
        {
            EditorBuildSettings.scenes = _originalScenes;
        }

        [Test]
        public void AddOrEnableScene_AppendsWithoutRemovingExistingScenes()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/Prototype.unity", true)
            };

            CommonspolyBuildSettingsUtility.AddOrEnableScene("Assets/Scenes/Online.unity");

            Assert.AreEqual(2, EditorBuildSettings.scenes.Length);
            Assert.AreEqual("Assets/Scenes/Prototype.unity", EditorBuildSettings.scenes[0].path);
            Assert.AreEqual("Assets/Scenes/Online.unity", EditorBuildSettings.scenes[1].path);
            Assert.IsTrue(EditorBuildSettings.scenes[0].enabled);
            Assert.IsTrue(EditorBuildSettings.scenes[1].enabled);
        }

        [Test]
        public void SetFirstScene_MovesMainMenuToStartupWithoutDroppingDestinations()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/Prototype.unity", true),
                new EditorBuildSettingsScene("Assets/Scenes/Online.unity", true)
            };

            CommonspolyBuildSettingsUtility.SetFirstScene("Assets/Scenes/MainMenu.unity");

            Assert.AreEqual(3, EditorBuildSettings.scenes.Length);
            Assert.AreEqual("Assets/Scenes/MainMenu.unity", EditorBuildSettings.scenes[0].path);
            Assert.AreEqual("Assets/Scenes/Prototype.unity", EditorBuildSettings.scenes[1].path);
            Assert.AreEqual("Assets/Scenes/Online.unity", EditorBuildSettings.scenes[2].path);
            Assert.IsTrue(EditorBuildSettings.scenes[0].enabled);
        }

        [Test]
        public void AddOrEnableScene_DoesNotDuplicateAnEnabledScene()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/Online.unity", true)
            };

            CommonspolyBuildSettingsUtility.AddOrEnableScene("Assets/Scenes/Online.unity");

            Assert.AreEqual(1, EditorBuildSettings.scenes.Length);
            Assert.IsTrue(EditorBuildSettings.scenes[0].enabled);
        }

        [Test]
        public void AddOrEnableScene_ReEnablesAnExistingDisabledScene()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/Prototype.unity", true),
                new EditorBuildSettingsScene("Assets/Scenes/Online.unity", false)
            };

            CommonspolyBuildSettingsUtility.AddOrEnableScene("Assets/Scenes/Online.unity");

            Assert.AreEqual(2, EditorBuildSettings.scenes.Length);
            Assert.IsTrue(EditorBuildSettings.scenes[0].enabled);
            Assert.IsTrue(EditorBuildSettings.scenes[1].enabled);
        }
    }
}
#endif
