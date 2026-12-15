#if UNITY_EDITOR
using Commonspoly.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyBuildCommandTests
    {
        [Test]
        public void TryResolveTarget_MapsWindows64()
        {
            BuildTarget target; BuildTargetGroup group; string extension;
            Assert.IsTrue(CommonspolyBuildCommand.TryResolveTarget("win64", out target, out group, out extension));
            Assert.AreEqual(BuildTarget.StandaloneWindows64, target);
            Assert.AreEqual(BuildTargetGroup.Standalone, group);
            Assert.AreEqual(".exe", extension);
        }

        [Test]
        public void TryResolveTarget_MapsLinux64()
        {
            BuildTarget target; BuildTargetGroup group; string extension;
            Assert.IsTrue(CommonspolyBuildCommand.TryResolveTarget("linux64", out target, out group, out extension));
            Assert.AreEqual(BuildTarget.StandaloneLinux64, target);
            Assert.AreEqual(BuildTargetGroup.Standalone, group);
            Assert.AreEqual(".x86_64", extension);
        }

        [Test]
        public void TryResolveTarget_MapsWebGl()
        {
            BuildTarget target; BuildTargetGroup group; string extension;
            Assert.IsTrue(CommonspolyBuildCommand.TryResolveTarget("webgl", out target, out group, out extension));
            Assert.AreEqual(BuildTarget.WebGL, target);
            Assert.AreEqual(BuildTargetGroup.WebGL, group);
            Assert.AreEqual(string.Empty, extension);
        }

        [Test]
        public void TryResolveTarget_MapsAndroid()
        {
            BuildTarget target; BuildTargetGroup group; string extension;
            Assert.IsTrue(CommonspolyBuildCommand.TryResolveTarget("android", out target, out group, out extension));
            Assert.AreEqual(BuildTarget.Android, target);
            Assert.AreEqual(BuildTargetGroup.Android, group);
            Assert.AreEqual(".apk", extension);
        }

        [Test]
        public void DefaultOutputPath_UsesWindowsExecutableExtension()
        {
            Assert.AreEqual("Builds/Windows64/Commonspoly.exe", CommonspolyBuildCommand.DefaultOutputPath("win64"));
        }

        [Test]
        public void DefaultOutputPath_UsesLinuxExecutableExtension()
        {
            Assert.AreEqual("Builds/Linux64/Commonspoly.x86_64", CommonspolyBuildCommand.DefaultOutputPath("linux64"));
        }

        [Test]
        public void DefaultOutputPath_UsesWebGlDirectory()
        {
            Assert.AreEqual("Builds/WebGL", CommonspolyBuildCommand.DefaultOutputPath("webgl"));
        }

        [Test]
        public void DefaultOutputPath_UsesAndroidApkExtension()
        {
            Assert.AreEqual("Builds/Android/Commonspoly.apk", CommonspolyBuildCommand.DefaultOutputPath("android"));
        }

        [Test]
        public void ScenePathFor_ResolvesPrototypeAndOnlineProfiles()
        {
            Assert.AreEqual("Assets/Scenes/CommonspolyPrototype.unity", CommonspolyBuildCommand.ScenePathFor("prototype"));
            Assert.AreEqual("Assets/Scenes/CommonspolyOnline.unity", CommonspolyBuildCommand.ScenePathFor("online"));
        }

        [Test]
        public void ScenePathFor_ResolvesMainMenu()
        {
            Assert.AreEqual("Assets/Scenes/CommonspolyMainMenu.unity",
                CommonspolyBuildCommand.ScenePathFor("menu"));
        }

        [Test]
        public void BuildScenePathsFor_MainMenuIncludesEveryNavigationDestination()
        {
            CollectionAssert.AreEqual(new[]
            {
                "Assets/Scenes/CommonspolyMainMenu.unity",
                "Assets/Scenes/CommonspolyPrototype.unity",
                "Assets/Scenes/CommonspolyOnline.unity"
            }, CommonspolyBuildCommand.BuildScenePathsFor("menu"));
        }

        [Test]
        public void BuildScenePathsFor_DirectPrototypeBuildIncludesOnlyPrototype()
        {
            CollectionAssert.AreEqual(new[]
            {
                "Assets/Scenes/CommonspolyPrototype.unity"
            }, CommonspolyBuildCommand.BuildScenePathsFor("prototype"));
        }

        [Test]
        public void ScenePathFor_RejectsUnknownProfile()
        {
            Assert.IsNull(CommonspolyBuildCommand.ScenePathFor("fantasy"));
        }
    }
}
#endif